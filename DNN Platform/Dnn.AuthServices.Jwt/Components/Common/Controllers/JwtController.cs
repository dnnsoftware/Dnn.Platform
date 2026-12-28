// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace Dnn.AuthServices.Jwt.Components.Common.Controllers
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net.Http;
    using System.Net.Http.Headers;
    using System.Security.Claims;
    using System.Security.Cryptography;
    using System.Text;

    using Dnn.AuthServices.Jwt.Auth;
    using Dnn.AuthServices.Jwt.Components.Entity;
    using Dnn.AuthServices.Jwt.Data;

    using DotNetNuke.Abstractions.Application;
    using DotNetNuke.Abstractions.Portals;
    using DotNetNuke.Common;
    using DotNetNuke.Entities.Controllers;
    using DotNetNuke.Entities.Host;
    using DotNetNuke.Entities.Portals;
    using DotNetNuke.Entities.Users;
    using DotNetNuke.Framework;
    using DotNetNuke.Instrumentation;
    using DotNetNuke.Security.Membership;
    using DotNetNuke.Security.Mfa;
    using DotNetNuke.Services.Log.EventLog;
    using DotNetNuke.Web.Api;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Logging;
    using Microsoft.IdentityModel.JsonWebTokens;
    using Microsoft.IdentityModel.Tokens;

    /// <summary>Controls JWT features.</summary>
    internal class JwtController(IHostSettings hostSettings)
        : ServiceLocator<IJwtController, JwtController>, IJwtController
    {
        /// <summary>The name of the authentication scheme header.</summary>
        public const string AuthScheme = "Bearer";

        private const int ClockSkew = 5; // in minutes; default for clock skew
        private const int DefaultSessionTokenTtlMinutes = 60; // in minutes = 1 hour
        private const int DefaultRenewalTokenTtlMinutes = 20160; // in minutes = 14 days
        private const string SessionClaimType = "sid";

        private static readonly ILogger<JwtController> Logger;
        private static readonly HashAlgorithm Hasher = SHA384.Create();
        private static readonly Encoding TextEncoder = Encoding.UTF8;
        private static object hasherLock = new object();

        private readonly IHostSettings hostSettings = hostSettings ??
                                                      new HostSettings(
                                                          new HostController(
#pragma warning disable CS0618 // Type or member is obsolete
                                                              new EventLogController(),
#pragma warning restore CS0618 // Type or member is obsolete
                                                              new Lazy<IPortalController>(() => PortalController.Instance)));

        /// <summary>Initializes static members of the <see cref="JwtController"/> class.</summary>
        static JwtController()
        {
            Logger = DnnLoggingController.GetLogger<JwtController>();
            ValidateConfiguration();
        }

        /// <summary>Initializes a new instance of the <see cref="JwtController"/> class.</summary>
        [Obsolete("Deprecated in DotNetNuke 10.2.4. Please use overload with IHostSettings. Scheduled removal in v12.0.0.")]
        public JwtController()
            : this(null)
        {
        }

        /// <inheritdoc />
        public string SchemeType => "JWT";

        /// <summary>Gets or sets a reference to the DNN data provider.</summary>
        public IDataService DataProvider { get; set; } = DataService.Instance;

        /// <summary>Gets the session token time-to-live in minutes.</summary>
        /// <remarks>This value can be configured in web.config appSettings using key "Jwt.SessionTokenTtlMinutes". If not specified, defaults to 60 minutes (1 hour).</remarks>
        private static int SessionTokenTtlMinutes
        {
            get
            {
                var setting = System.Configuration.ConfigurationManager.AppSettings["Jwt.SessionTokenTtlMinutes"];
                if (!string.IsNullOrEmpty(setting) && int.TryParse(setting, out var value) && value > 0)
                {
                    return value;
                }

                return DefaultSessionTokenTtlMinutes;
            }
        }

        /// <summary>Gets the renewal token time-to-live in minutes.</summary>
        /// <remarks>This value can be configured in web.config appSettings using key "Jwt.RenewalTokenTtlMinutes". If not specified, defaults to 20160 minutes (14 days).</remarks>
        private static int RenewalTokenTtlMinutes
        {
            get
            {
                var setting = System.Configuration.ConfigurationManager.AppSettings["Jwt.RenewalTokenTtlMinutes"];
                if (!string.IsNullOrEmpty(setting) && int.TryParse(setting, out var value) && value > 0)
                {
                    return value;
                }

                return DefaultRenewalTokenTtlMinutes;
            }
        }

        private static string NewSessionId => DateTime.UtcNow.Ticks.ToString("x16") + Guid.NewGuid().ToString("N").Substring(16);

        /// <inheritdoc />
        public string ValidateToken(HttpRequestMessage request)
        {
            if (!JwtAuthMessageHandler.IsEnabled)
            {
                Logger.LogTrace("{SchemeType} is not registered/enabled in web.config file", this.SchemeType);
                return null;
            }

            var authorization = this.ValidateAuthHeader(request?.Headers.Authorization);
            return string.IsNullOrEmpty(authorization) ? null : this.ValidateAuthorizationValue(authorization);
        }

        /// <inheritdoc />
        public bool LogoutUser(HttpRequestMessage request)
        {
            if (!JwtAuthMessageHandler.IsEnabled)
            {
                Logger.LogTrace("{SchemeType} is not registered/enabled in web.config file", this.SchemeType);
                return false;
            }

            var rawToken = this.ValidateAuthHeader(request?.Headers.Authorization);
            if (string.IsNullOrEmpty(rawToken))
            {
                return false;
            }

            var jwt = new JsonWebToken(rawToken);
            var sessionId = GetJwtSessionValue(jwt);
            if (string.IsNullOrEmpty(sessionId))
            {
                Logger.LogTrace("Session ID not found in the claim");

                return false;
            }

            this.DataProvider.DeleteToken(sessionId);
            return true;
        }

        /// <inheritdoc />
        public LoginResultData LoginUser(HttpRequestMessage request, LoginData loginData)
        {
            if (!JwtAuthMessageHandler.IsEnabled)
            {
                Logger.LogTrace("{SchemeType} is not registered/enabled in web.config file", this.SchemeType);
                return EmptyWithError("disabled");
            }

            var obsoletePortalSettings = PortalSettings.Current;
            IPortalSettings portalSettings = obsoletePortalSettings;
            if (portalSettings == null)
            {
                Logger.LogTrace("portalSettings = null");
                return EmptyWithError("no-portal");
            }

            IPortalAliasInfo portalAlias = obsoletePortalSettings.PortalAlias;
            var status = UserLoginStatus.LOGIN_FAILURE;
            var ipAddress = request.GetIPAddress() ?? string.Empty;
            var userInfo = UserController.ValidateUser(
                portalSettings.PortalId,
                loginData.Username,
                loginData.Password,
                "DNN",
                string.Empty,
                AuthScheme,
                ipAddress,
                ref status);

            if (userInfo == null)
            {
                Logger.LogTrace("user = null");
                return EmptyWithError("bad-credentials");
            }

            var valid =
                status is UserLoginStatus.LOGIN_SUCCESS
                    or UserLoginStatus.LOGIN_SUPERUSER
#pragma warning disable 618 // Obsolete
                    or UserLoginStatus.LOGIN_INSECUREADMINPASSWORD
                    or UserLoginStatus.LOGIN_INSECUREHOSTPASSWORD;
#pragma warning restore 618 // Obsolete

            if (!valid)
            {
                Logger.LogTrace("login status {status}", status);
                return EmptyWithError("bad-credentials");
            }

            var mfaResult = CheckMfa(userInfo, portalSettings, loginData);
            if (mfaResult != null)
            {
                Logger.LogTrace("multi-factor authentication: {error}", mfaResult.Error);
                return mfaResult;
            }

            // save hash values in DB so no one with access can create JWT header from existing data
            var sessionId = NewSessionId;
            var now = DateTime.UtcNow;
            string renewalToken;
            lock (hasherLock)
            {
                renewalToken = EncodeBase64(Hasher.ComputeHash(Guid.NewGuid().ToByteArray()));
            }

            var persistedToken = new PersistedToken
            {
                TokenId = sessionId,
                UserId = userInfo.UserID,
                TokenExpiry = now.AddMinutes(SessionTokenTtlMinutes),
                RenewalExpiry = now.AddMinutes(RenewalTokenTtlMinutes),
                RenewalHash = GetHashedStr(renewalToken),
            };

            var secret = ObtainSecret(sessionId, portalSettings.GUID, userInfo.Membership.LastPasswordChangeDate);
            var accessToken = CreateJwtToken(
                secret,
                portalAlias.HttpAlias,
                persistedToken,
                userInfo.Roles);

            persistedToken.TokenHash = GetHashedStr(accessToken);
            this.DataProvider.AddToken(persistedToken);

            return new LoginResultData
            {
                UserId = userInfo.UserID,
                DisplayName = userInfo.DisplayName,
                AccessToken = accessToken,
                RenewalToken = renewalToken,
            };
        }

        /// <inheritdoc />
        public LoginResultData RenewToken(HttpRequestMessage request, string renewalToken)
        {
            if (!JwtAuthMessageHandler.IsEnabled)
            {
                Logger.LogTrace("{SchemeType} is not registered/enabled in web.config file", this.SchemeType);
                return EmptyWithError("disabled");
            }

            var rawToken = this.ValidateAuthHeader(request?.Headers.Authorization);
            if (string.IsNullOrEmpty(rawToken))
            {
                return EmptyWithError("bad-credentials");
            }

            var jwt = GetAndValidateJwt(rawToken, false);
            if (jwt == null)
            {
                return EmptyWithError("bad-jwt");
            }

            var sessionId = GetJwtSessionValue(jwt);
            if (string.IsNullOrEmpty(sessionId))
            {
                Logger.LogTrace("Session ID {sessionId} not found in the claim", sessionId);

                return EmptyWithError("bad-claims");
            }

            var persistedToken = this.DataProvider.GetTokenById(sessionId);
            if (persistedToken == null)
            {
                Logger.LogTrace("Token not found in DB");

                return EmptyWithError("not-found");
            }

            if (persistedToken.RenewalExpiry <= DateTime.UtcNow)
            {
                Logger.LogTrace("Token can't be renewed anymore");

                return EmptyWithError("not-more-renewal");
            }

            if (persistedToken.RenewalHash != GetHashedStr(renewalToken))
            {
                Logger.LogTrace("Invalid renewal token");

                return EmptyWithError("bad-token");
            }

            if (persistedToken.TokenHash != GetHashedStr(rawToken))
            {
                Logger.LogTrace("Invalid access token");

                return EmptyWithError("bad-token");
            }

            var userInfo = this.TryGetUser(jwt, false);
            if (userInfo == null)
            {
                Logger.LogTrace("User not found in DB");

                return EmptyWithError("not-found");
            }

            if (persistedToken.UserId != userInfo.UserID)
            {
                Logger.LogTrace("Mismatch token and user");

                return EmptyWithError("bad-token");
            }

            return this.UpdateToken(renewalToken, persistedToken, userInfo);
        }

        /// <inheritdoc />
        protected override Func<IJwtController> GetFactory()
        {
            return () => new JwtController(null);
        }

        private static LoginResultData EmptyWithError(string error)
        {
            return new LoginResultData { Error = error, };
        }

        /// <summary>Checks the code for multi-factor authentication, or asks for one, if the site requires it.</summary>
        /// <param name="user">The user whose password was accepted.</param>
        /// <param name="portalSettings">The site.</param>
        /// <param name="loginData">The login data.</param>
        /// <returns>The error to return, or <see langword="null"/> if the user can log in.</returns>
        private static LoginResultData CheckMfa(UserInfo user, IPortalSettings portalSettings, LoginData loginData)
        {
            var mfaController = Globals.GetCurrentServiceProvider().GetRequiredService<IMfaController>();
            var provider = mfaController.GetProvider(portalSettings.PortalId);
            if (provider == null)
            {
                return null;
            }

            if (!mfaController.IsEnrolled(user.UserID, portalSettings.PortalId))
            {
                return MfaSetupRequired(portalSettings);
            }

            if (string.IsNullOrEmpty(loginData.MfaCode))
            {
                var challenge = mfaController.Start(user, portalSettings);
                return challenge.SendFailed
                    ? EmptyWithError("mfa-send-failed")
                    : new LoginResultData { Error = "mfa-required", MfaToken = challenge.Token, MfaInstructions = provider.GetInstructions(false), };
            }

            return mfaController.Verify(user, portalSettings.PortalId, loginData.MfaToken, loginData.MfaCode).Status switch
            {
                MfaVerifyStatus.Verified => null,
                MfaVerifyStatus.Recovered => MfaSetupRequired(portalSettings),
                MfaVerifyStatus.LockedOut => EmptyWithError("mfa-locked-out"),
                _ => EmptyWithError("bad-mfa-code"),
            };
        }

        /// <summary>Sends the user to the login page, which shows the setup and the instructions of the provider.</summary>
        /// <param name="portalSettings">The site.</param>
        /// <returns>The error with the URL of the login page.</returns>
        private static LoginResultData MfaSetupRequired(IPortalSettings portalSettings)
        {
            return new LoginResultData { Error = "mfa-setup-required", MfaSetupUrl = Globals.LoginURL(string.Empty, false, portalSettings), };
        }

        private static string CreateJwtToken(byte[] symmetricKey, string issuer, PersistedToken persistedToken, IEnumerable<string> roles)
        {
            var signingCredentials = new SigningCredentials(
                new SymmetricSecurityKey(symmetricKey),
                "http://www.w3.org/2001/04/xmldsig-more#hmac-sha256",
                "http://www.w3.org/2001/04/xmlenc#sha256");

            var subject = new ClaimsIdentity();
            subject.AddClaim(new Claim(SessionClaimType, persistedToken.TokenId));

            // Add roles using both the standard schema URI (ClaimTypes.Role) for standards compliance
            // and the legacy "role" claim type for backward compatibility with existing consumers
            foreach (var role in roles)
            {
                subject.AddClaim(new Claim(ClaimTypes.Role, role));
                subject.AddClaim(new Claim("role", role));
            }

            // Add deprecation notice for the legacy "role" claim format
            subject.AddClaim(new Claim(
                "dnn:deprecation:role",
                "The role claim is deprecated. Use http://schemas.microsoft.com/ws/2008/06/identity/claims/role instead. The role claim will be removed in DNN v12.0.0."));

            var notBefore = DateTime.UtcNow.AddMinutes(-ClockSkew);
            var expires = persistedToken.TokenExpiry;
            var tokenDescriptor = new SecurityTokenDescriptor
            {
                Issuer = issuer,
                NotBefore = notBefore,
                Expires = expires,
                Subject = subject,
                SigningCredentials = signingCredentials,
            };
            var tokenHandler = new JsonWebTokenHandler();
            return tokenHandler.CreateToken(tokenDescriptor);
        }

        private static JsonWebToken GetAndValidateJwt(string rawToken, bool checkExpiry)
        {
            JsonWebToken jwt;
            try
            {
                jwt = new JsonWebToken(rawToken);
            }
            catch (Exception ex)
            {
                Logger.LogError(ex, "Unable to construct JWT object from authorization value.");
                return null;
            }

            if (checkExpiry)
            {
                var now = DateTime.UtcNow;
                if (now < jwt.ValidFrom || now > jwt.ValidTo)
                {
                    Logger.LogTrace("Token is expired");

                    return null;
                }
            }

            var sessionId = GetJwtSessionValue(jwt);
            if (string.IsNullOrEmpty(sessionId))
            {
                Logger.LogTrace("Invalid session ID {sessionId} claim", sessionId);

                return null;
            }

            return jwt;
        }

        private static string GetJwtSessionValue(JsonWebToken jwt)
        {
            var sessionClaim = jwt?.Claims?.FirstOrDefault(claim => SessionClaimType.Equals(claim.Type));
            return sessionClaim?.Value;
        }

        private static byte[] ObtainSecret(string sessionId, Guid portalGuid, DateTime userCreationDate)
        {
            // The secret should contain unpredictable components that can't be inferred from the JWT string.
            var secretText = string.Join(".", sessionId, portalGuid.ToString("N"), userCreationDate.ToUniversalTime().ToString("O"));
            return TextEncoder.GetBytes(secretText);
        }

        private static string DecodeBase64(string b64Str)
        {
            // fix Base64 string padding
            var mod = b64Str.Length % 4;
            if (mod != 0)
            {
                b64Str += new string('=', 4 - mod);
            }

            return TextEncoder.GetString(Convert.FromBase64String(b64Str));
        }

        private static string EncodeBase64(byte[] data)
        {
            return Convert.ToBase64String(data).TrimEnd('=');
        }

        private static string GetHashedStr(string data)
        {
            string hash;
            lock (hasherLock)
            {
                hash = EncodeBase64(Hasher.ComputeHash(TextEncoder.GetBytes(data)));
            }

            return hash;
        }

        /// <summary>Validates the JWT configuration settings at startup.</summary>
        private static void ValidateConfiguration()
        {
            var sessionTtl = SessionTokenTtlMinutes;
            var renewalTtl = RenewalTokenTtlMinutes;

            // Check if session token TTL exceeds renewal token TTL
            if (sessionTtl > renewalTtl)
            {
                Logger.LogWarning(
                    $"JWT Configuration Warning: SessionTokenTtlMinutes ({sessionTtl} minutes) exceeds RenewalTokenTtlMinutes ({renewalTtl} minutes). " +
                    $"Session tokens will be capped at the renewal period. This configuration may cause unexpected behavior. " +
                    $"Please ensure SessionTokenTtlMinutes <= RenewalTokenTtlMinutes in web.config.");
            }

            // Warn about very short session tokens (less than 5 minutes)
            if (sessionTtl < 5)
            {
                Logger.LogWarning(
                    $"JWT Configuration Warning: SessionTokenTtlMinutes is set to {sessionTtl} minutes, which is very short. " +
                    $"This may cause frequent re-authentication requests. Recommended minimum: 15 minutes.");
            }

            // Warn about very long session tokens (more than 24 hours)
            if (sessionTtl > 1440)
            {
                Logger.LogWarning(
                    $"JWT Configuration Warning: SessionTokenTtlMinutes is set to {sessionTtl} minutes ({sessionTtl / 60} hours), which is very long. " +
                    $"This may pose a security risk. Recommended maximum: 1440 minutes (24 hours).");
            }

            // Warn about very short renewal tokens (less than 1 hour)
            if (renewalTtl < 60)
            {
                Logger.LogWarning(
                    $"JWT Configuration Warning: RenewalTokenTtlMinutes is set to {renewalTtl} minutes, which is very short. " +
                    $"Users will need to re-login frequently. Recommended minimum: 1440 minutes (1 day).");
            }

            // Warn about very long renewal tokens (more than 90 days)
            if (renewalTtl > 129600)
            {
                Logger.LogWarning(
                    $"JWT Configuration Warning: RenewalTokenTtlMinutes is set to {renewalTtl} minutes ({renewalTtl / 1440} days), which is very long. " +
                    $"This may pose a security risk. Recommended maximum: 43200 minutes (30 days).");
            }

            // Log the current configuration at info level
            Logger.LogInformation(
                $"JWT Token Configuration: SessionTokenTtlMinutes={sessionTtl} ({sessionTtl / 60.0:F1} hours), " +
                $"RenewalTokenTtlMinutes={renewalTtl} ({renewalTtl / 1440.0:F1} days)");
        }

        private LoginResultData UpdateToken(string renewalToken, PersistedToken persistedToken, UserInfo userInfo)
        {
            var expiry = DateTime.UtcNow.AddMinutes(SessionTokenTtlMinutes);
            if (expiry > persistedToken.RenewalExpiry)
            {
                // don't extend beyond renewal expiry and make sure it is marked in UTC
                expiry = new DateTime(persistedToken.RenewalExpiry.Ticks, DateTimeKind.Utc);
            }

            persistedToken.TokenExpiry = expiry;

            var obsoletePortalSettings = PortalSettings.Current;
            IPortalSettings portalSettings = obsoletePortalSettings;
            IPortalAliasInfo portalAlias = obsoletePortalSettings.PortalAlias;
            var secret = ObtainSecret(persistedToken.TokenId, portalSettings.GUID, userInfo.Membership.LastPasswordChangeDate);
            var accessToken = CreateJwtToken(secret, portalAlias.HttpAlias, persistedToken, userInfo.Roles);

            // save hash values in DB so no one with access can create JWT header from existing data
            persistedToken.TokenHash = GetHashedStr(accessToken);
            this.DataProvider.UpdateToken(persistedToken);

            return new LoginResultData
            {
                UserId = userInfo.UserID,
                DisplayName = userInfo.DisplayName,
                AccessToken = accessToken,
                RenewalToken = renewalToken,
            };
        }

        /// <summary>Checks for Authorization header and validates it is JWT scheme. If successful, it returns the token string.</summary>
        /// <param name="authHdr">The request authorization header.</param>
        /// <returns>The JWT passed in the request; otherwise, it returns null.</returns>
        private string ValidateAuthHeader(AuthenticationHeaderValue authHdr)
        {
            if (authHdr == null)
            {
                ////if (Logger.IsTraceEnabled) Logger.LogTrace("Authorization header not present in the request"); // too verbose; shows in all web requests
                return null;
            }

            if (!string.Equals(authHdr.Scheme, AuthScheme, StringComparison.CurrentCultureIgnoreCase))
            {
                Logger.LogTrace("Authorization header scheme in the request is not equal to {SchemeType}", this.SchemeType);

                return null;
            }

            var authorization = authHdr.Parameter;
            if (string.IsNullOrEmpty(authorization))
            {
                Logger.LogTrace("Missing authorization header value in the request");

                return null;
            }

            return authorization;
        }

        private string ValidateAuthorizationValue(string authorization)
        {
            var parts = authorization.Split('.');
            if (parts.Length < 3)
            {
                Logger.LogTrace("Token must have [header:claims:signature] parts at least");

                return null;
            }

            var decoded = DecodeBase64(parts[0]);
            if (decoded.IndexOf("\"" + this.SchemeType + "\"", StringComparison.InvariantCultureIgnoreCase) < 0)
            {
                Logger.LogTrace("This is not a {SchemeType} authentication scheme.", this.SchemeType);

                return null;
            }

            var jwt = GetAndValidateJwt(authorization, true);
            if (jwt == null)
            {
                return null;
            }

            if (!this.IsValidSchemeType(jwt))
            {
                return null;
            }

            var userInfo = this.TryGetUser(jwt, true);
            return userInfo?.Username;
        }

        private bool IsValidSchemeType(JsonWebToken token)
        {
            if (!this.SchemeType.Equals(token.Typ, StringComparison.OrdinalIgnoreCase))
            {
                Logger.LogTrace("Unsupported authentication scheme type {Type}", token.Typ);

                return false;
            }

            return true;
        }

        private UserInfo TryGetUser(JsonWebToken jwt, bool checkExpiry)
        {
            // validate against DB saved data
            var sessionId = GetJwtSessionValue(jwt);
            var persistedToken = this.DataProvider.GetTokenById(sessionId);
            if (persistedToken == null)
            {
                Logger.LogTrace("Token not found in DB");

                return null;
            }

            if (checkExpiry)
            {
                var now = DateTime.UtcNow;
                if (now > persistedToken.TokenExpiry || now > persistedToken.RenewalExpiry)
                {
                    Logger.LogTrace("DB Token is expired");

                    return null;
                }
            }

            if (persistedToken.TokenHash != GetHashedStr(jwt.EncodedToken))
            {
                Logger.LogTrace("Mismatch data in received token");

                return null;
            }

            var portalSettings = PortalController.Instance.GetCurrentSettings();
            if (portalSettings == null)
            {
                Logger.LogTrace("Unable to retrieve portal settings");
                return null;
            }

            var userInfo = UserController.GetUserById(this.hostSettings, portalSettings.PortalId, persistedToken.UserId);
            if (userInfo == null)
            {
                Logger.LogTrace("Invalid user {userId} for portal {portalId}", persistedToken.UserId, portalSettings.PortalId);

                return null;
            }

            var status = UserController.ValidateUser(userInfo, portalSettings.PortalId, false);
            var valid = status is UserValidStatus.VALID or UserValidStatus.UPDATEPROFILE or UserValidStatus.UPDATEPASSWORD;

            if (!valid)
            {
                Logger.LogTrace("Inactive user status {status}", status);

                return null;
            }

            if (!userInfo.Membership.Approved)
            {
                Logger.LogTrace("Non Approved user id {userId} name {userName}", userInfo.UserID, userInfo.Username);

                return null;
            }

            if (userInfo.IsDeleted)
            {
                Logger.LogTrace("Deleted user id {userId} name {userName}", userInfo.UserID, userInfo.Username);

                return null;
            }

            return userInfo;
        }
    }
}
