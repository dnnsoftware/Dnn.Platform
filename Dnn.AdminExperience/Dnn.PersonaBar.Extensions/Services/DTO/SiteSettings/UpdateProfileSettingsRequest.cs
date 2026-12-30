// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information
namespace Dnn.PersonaBar.SiteSettings.Services.Dto
{
    using Newtonsoft.Json;

    public class UpdateProfileSettingsRequest
    {
        public int? PortalId { get; set; }

        public bool RedirectOldProfileUrl { get; set; }

        public string VanityUrlPrefix { get; set; }

        public int ProfileDefaultVisibility { get; set; }

        public bool ProfileDisplayVisibility { get; set; }

        /// <summary>Gets or sets the name of the MFA method for login, empty for none, or <see langword="null"/> to keep the current value.</summary>
        public string MfaProvider { get; set; }

        /// <summary>Gets or sets the number of wrong MFA codes before a lockout, or <see langword="null"/> to keep the current value.</summary>
        public int? MfaMaxFailures { get; set; }

        /// <summary>Gets or sets the duration of an MFA lockout, or <see langword="null"/> to keep the current value.</summary>
        public int? MfaLockoutMinutes { get; set; }
    }
}
