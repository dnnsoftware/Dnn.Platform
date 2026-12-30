// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace DotNetNuke.Services.GeneratedImage;

using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web;

using DotNetNuke.Abstractions.Logging;
using DotNetNuke.Common.Utilities;
using DotNetNuke.Entities.Portals;
using DotNetNuke.Entities.Users;
using DotNetNuke.Services.GeneratedImage.ImageQuantization;
using DotNetNuke.Services.Log.EventLog;
using DotNetNuke.Services.UserRequest;

/// <summary>A helper for <see cref="ImageHandler"/>.</summary>
internal class ImageHandlerInternal
{
    private static readonly TimeSpan DefaultClientCacheExpiration = new TimeSpan(0, 10, 0);

    private readonly IEventLogger eventLogger;
    private readonly IImageStore imageStore;
    private readonly DateTime? now;
    private TimeSpan clientCacheExpiration = DefaultClientCacheExpiration;

    /// <summary>Initializes a new instance of the <see cref="ImageHandlerInternal"/> class.</summary>
    /// <param name="eventLogger">The event logger.</param>
    public ImageHandlerInternal(IEventLogger eventLogger)
    {
        this.eventLogger = eventLogger;

        this.ContentType = ImageFormat.Jpeg;
        this.ImageCompression = 95;
        this.ImageTransforms = [];
        this.AllowStandalone = false;
    }

    /// <summary>Initializes a new instance of the <see cref="ImageHandlerInternal"/> class.</summary>
    /// <param name="eventLogger">The event logger.</param>
    /// <param name="imageStore">The image store.</param>
    /// <param name="now">The current <see cref="DateTime"/>.</param>
    internal ImageHandlerInternal(IEventLogger eventLogger, IImageStore imageStore, DateTime now)
        : this(eventLogger)
    {
        this.imageStore = imageStore;
        this.now = now;
    }

    public TimeSpan ClientCacheExpiration
    {
        get
        {
            return this.clientCacheExpiration;
        }

        set
        {
            if (value.Ticks < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "ClientCacheExpiration must be positive");
            }

            this.clientCacheExpiration = value;
            this.EnableClientCache = true;
        }
    }

    public ImageFormat ContentType { get; set; }

    public long ImageCompression { get; set; }

    [SuppressMessage("Microsoft.Performance", "CA1822:MarkMembersAsStatic", Justification = "Breaking change")]
    public int IPCountMax
    {
        get => IPCount.MaxCount;
        set => IPCount.MaxCount = value;
    }

    [SuppressMessage("Microsoft.Performance", "CA1822:MarkMembersAsStatic", Justification = "Breaking change")]
    public TimeSpan IpCountPurgeInterval
    {
        get => IPCount.PurgeInterval;
        set => IPCount.PurgeInterval = value;
    }

    public bool EnableClientCache { get; set; }

    public bool EnableServerCache { get; set; }

    public bool EnableIPCount { get; set; }

    public bool AllowStandalone { get; set; }

    public string[] AllowedDomains { get; set; }

    public bool LogSecurity { get; set; }

    public List<ImageTransform> ImageTransforms { get; private set; }

    private DateTime DateTime_Now => this.now ?? DateTime.Now;

    private IImageStore ImageStore => this.imageStore ?? DiskImageStore.Instance;

    public void HandleImageRequest(HttpContextBase context, Func<NameValueCollection, ImageInfo> imageGenCallback, string uniqueIdStringSeed)
    {
        context.Response.Clear();

        var ipAddress = UserRequestIPAddressController.Instance.GetUserRequestIPAddress(context.Request);

        // Check if allowed standalone
        if (!this.AllowStandalone && context.Request.UrlReferrer == null && !context.Request.IsLocal)
        {
            const string Message = "Not allowed to use standalone";
            if (this.LogSecurity)
            {
                ILogInfo logInfo = new LogInfo
                {
                    LogTypeKey = nameof(EventLogType.ADMIN_ALERT),
                };
                logInfo.LogUserId = PortalSettings.Current.UserId;
                logInfo.LogPortalId = PortalSettings.Current.PortalId;
                logInfo.AddProperty("DnnImageHandler", Message);
                logInfo.AddProperty("IP", ipAddress);
                this.eventLogger.AddLog(logInfo);
            }

            context.Response.StatusCode = 403;
            context.Response.StatusDescription = Message;
            context.Response.End();
            return;
        }

        // Check if domain is allowed to embed image
        if (!string.IsNullOrEmpty(this.AllowedDomains[0]) &&
            context.Request.UrlReferrer != null &&
            !context.Request.UrlReferrer.Host.Equals(context.Request.Url.Host, StringComparison.OrdinalIgnoreCase))
        {
            var allowed = false;
            var allowedDomains = string.Empty;
            foreach (var allowedDomain in this.AllowedDomains)
            {
                if (string.IsNullOrEmpty(allowedDomain))
                {
                    continue;
                }

                allowedDomains += allowedDomain + ",";
                if (context.Request.UrlReferrer.Host.Contains(allowedDomain, StringComparison.OrdinalIgnoreCase))
                {
                    allowed = true;
                }
            }

            if (!allowed)
            {
                var message = $"Not allowed to use from referrer '{context.Request.UrlReferrer.Host}'";
                if (this.LogSecurity)
                {
                    ILogInfo logInfo = new LogInfo
                    {
                        LogTypeKey = nameof(EventLogType.ADMIN_ALERT),
                    };
                    logInfo.LogUserId = PortalSettings.Current.UserId;
                    logInfo.LogPortalId = PortalSettings.Current.PortalId;
                    logInfo.AddProperty("DnnImageHandler", message);
                    logInfo.AddProperty("IP", ipAddress);

#pragma warning disable CA1507 // Use nameof in place of string
                    logInfo.AddProperty("AllowedDomains", allowedDomains);
#pragma warning restore CA1507

                    this.eventLogger.AddLog(logInfo);
                }

                context.Response.StatusCode = 403;
                context.Response.StatusDescription = "Forbidden";
                context.Response.End();
                return;
            }
        }

        // Generate Image
        var imageMethodData = imageGenCallback(context.Request.QueryString);

        context.Response.ContentType = GetImageMimeType(this.ContentType);
        if (imageMethodData == null)
        {
            throw new InvalidOperationException("The DnnImageHandler cannot return null.");
        }

        if (imageMethodData.IsEmptyImage)
        {
            this.RespondNotServed(context, imageMethodData.Image);
            return;
        }

        string cacheId = this.GetUniqueIdString(context, uniqueIdStringSeed);

        var userId = -1;
        var cacheCleared = false;
        var isProfilePic = "profilepic".Equals(context.Request.QueryString["mode"], StringComparison.OrdinalIgnoreCase);
        if (isProfilePic)
        {
            if (int.TryParse(context.Request.QueryString["userId"], out userId))
            {
                cacheCleared = this.ClearDiskImageCacheIfNecessary(userId, PortalSettings.Current.PortalId, cacheId);
            }
        }

        var isAuthorizedProfilePicRequest = !isProfilePic || userId <= 0 || IsPicVisibleToCurrentUser(userId);
        if (!isAuthorizedProfilePicRequest)
        {
            const string message = "Not allowed to see profile picture";

            if (this.LogSecurity)
            {
                ILogInfo logInfo = new LogInfo
                {
                    LogTypeKey = nameof(EventLogType.ADMIN_ALERT),
                };
                logInfo.LogUserId = PortalSettings.Current.UserId;
                logInfo.LogPortalId = PortalSettings.Current.PortalId;
                logInfo.AddProperty("DnnImageHandler", message);
                logInfo.AddProperty("IP", ipAddress);
                this.eventLogger.AddLog(logInfo);
            }

            ReturnDefaultProfilePicture(context);
            return;
        }

        // Handle client cache
        var cachePolicy = context.Response.Cache;
        cachePolicy.SetValidUntilExpires(true);
        if (this.EnableClientCache)
        {
            if (!string.IsNullOrEmpty(context.Request.Headers["If-Modified-Since"]) && !string.IsNullOrEmpty(context.Request.Headers["If-None-Match"]) && !cacheCleared)
            {
                var provider = CultureInfo.InvariantCulture;
                var lastMod = DateTime.ParseExact(context.Request.Headers["If-Modified-Since"], "r", provider).ToLocalTime();
                var etag = context.Request.Headers["If-None-Match"];
                if (lastMod + this.ClientCacheExpiration > this.DateTime_Now && etag == cacheId)
                {
                    context.Response.StatusCode = 304;
                    context.Response.StatusDescription = "Not Modified";
                    context.Response.End();
                    return;
                }
            }

            cachePolicy.SetCacheability(HttpCacheability.Public);
            cachePolicy.SetLastModified(this.DateTime_Now);
            cachePolicy.SetExpires(this.DateTime_Now + this.ClientCacheExpiration);
            cachePolicy.SetETag(cacheId);
        }

        // Handle Server cache
        if (this.EnableServerCache)
        {
            if (this.ImageStore.TryTransmitIfContains(cacheId, context.Response))
            {
                context.Response.Flush();
                return;
            }
        }

        // Check IP Count boundaries
        if (this.EnableIPCount)
        {
            if (!IPCount.CheckIp(ipAddress))
            {
                const string Message = "Too many requests";

                if (this.LogSecurity)
                {
                    ILogInfo logInfo = new LogInfo
                    {
                        LogTypeKey = nameof(EventLogType.ADMIN_ALERT),
                    };
                    logInfo.LogUserId = PortalSettings.Current.UserId;
                    logInfo.LogPortalId = PortalSettings.Current.PortalId;
                    logInfo.AddProperty("DnnImageHandler", Message);
                    logInfo.AddProperty("IP", ipAddress);
                    this.eventLogger.AddLog(logInfo);
                }

                context.Response.StatusCode = 429;
                context.Response.StatusDescription = Message;
                context.Response.End();
                return;
            }
        }

        if (imageMethodData.HttpStatusCode != null)
        {
            context.Response.StatusCode = (int)imageMethodData.HttpStatusCode;
            context.Response.End();
            return;
        }

        using (var imageOutputBuffer = new MemoryStream())
        {
            Debug.Assert(!(imageMethodData.Image == null && imageMethodData.ImageByteBuffer == null), "Image or ImageByteBuffer must have a value");
            Image image = null;
            if (imageMethodData.Image != null)
            {
                image = this.GetImageThroughTransforms(imageMethodData.Image);
            }
            else if (imageMethodData.ImageByteBuffer != null)
            {
                image = this.GetImageThroughTransforms(imageMethodData.ImageByteBuffer);
            }

            // Nothing came back out of the transforms, so there is no image to send. Answering
            // the same way as a request for something that is not there keeps the two cases
            // from being told apart by the response.
            if (image == null)
            {
                RespondNotFound(context);
                return;
            }

            this.RenderImage(image, imageOutputBuffer);

            var buffer = imageOutputBuffer.GetBuffer();

            context.Response.OutputStream.Write(buffer, 0, buffer.Length);

            if (this.EnableServerCache)
            {
                this.ImageStore.Add(cacheId, buffer);
            }

            context.Response.End();
        }
    }

    internal static string GetImageMimeType(ImageFormat format)
    {
        string mimeType = "image/x-unknown";

        if (format.Equals(ImageFormat.Gif))
        {
            mimeType = "image/gif";
        }
        else if (format.Equals(ImageFormat.Jpeg))
        {
            mimeType = "image/jpeg";
        }
        else if (format.Equals(ImageFormat.Png))
        {
            mimeType = "image/png";
        }
        else if (format.Equals(ImageFormat.Bmp) || format.Equals(ImageFormat.MemoryBmp))
        {
            mimeType = "image/bmp";
        }
        else if (format.Equals(ImageFormat.Tiff))
        {
            mimeType = "image/tiff";
        }
        else if (format.Equals(ImageFormat.Icon))
        {
            mimeType = "image/x-icon";
        }

        return mimeType;
    }

    private static string GetIdFromBytes(byte[] buffer)
    {
        using var hasher = CryptographyUtils.CreateSHA256();
        var sb = new StringBuilder();
        foreach (var b in hasher.ComputeHash(buffer))
        {
            sb.Append(b.ToString("X2", CultureInfo.InvariantCulture));
        }

        return sb.ToString();
    }

    /// <summary>Returns the encoder for the specified mime type.</summary>
    /// <param name="mimeType">The mime type of the content.</param>
    /// <returns>ImageCodecInfo.</returns>
    private static ImageCodecInfo GetEncoderInfo(string mimeType)
    {
        var encoders = ImageCodecInfo.GetImageEncoders();
        return encoders.FirstOrDefault(x => x.MimeType == mimeType);
    }

    private static bool IsPicVisibleToCurrentUser(int profileUserId)
    {
        var settings = PortalController.Instance.GetCurrentSettings();
        var profileUser = UserController.Instance.GetUser(settings.PortalId, profileUserId);

        var photoProperty = profileUser?.Profile.GetProperty("Photo");
        if (photoProperty == null)
        {
            return false;
        }

        var currentUser = UserController.Instance.GetCurrentUserInfo();
        return ProfilePropertyAccess.CheckAccessLevel(settings, photoProperty, currentUser, profileUser);
    }

    private static void RespondNotFound(HttpContextBase context)
    {
        // Every request the handler will not answer with an image gets the same response, so
        // that the reason it was not answered cannot be read off the status, the body or the
        // cache headers.
        context.Response.Clear();
        context.Response.Cache.SetCacheability(HttpCacheability.NoCache);
        context.Response.Cache.SetNoServerCaching();
        context.Response.Cache.SetNoStore();
        context.Response.StatusCode = 404;
        context.Response.StatusDescription = "Not Found";
        context.Response.End();
    }

    private static void ReturnDefaultProfilePicture(HttpContextBase context)
    {
        context.Response.Cache.SetCacheability(HttpCacheability.Private);
        context.Response.Cache.SetNoServerCaching();
        context.Response.Cache.SetNoStore();
        context.Response.ContentType = "image/gif";
        context.Response.WriteFile(context.Server.MapPath("~/images/no_avatar.gif"));
        context.Response.End();
    }

    private void RespondNotServed(HttpContextBase context, Image image)
    {
        // Every request the handler refuses gets the same response: the NoImage image, with the
        // same cache headers. Which image that is depends only on the request's own NoImage
        // parameter, never on why the request was refused, so the reason cannot be read off the
        // response.
        context.Response.Cache.SetCacheability(HttpCacheability.NoCache);
        context.Response.Cache.SetNoServerCaching();
        context.Response.Cache.SetNoStore();

        using var imageOutputBuffer = new MemoryStream();
        this.RenderImage(image, imageOutputBuffer);
        var buffer = imageOutputBuffer.GetBuffer();
        context.Response.OutputStream.Write(buffer, 0, buffer.Length);
        context.Response.End();
    }

    private string GetUniqueIdString(HttpContextBase context, string uniqueIdStringSeed)
    {
        var builder = new StringBuilder();
        builder.Append(uniqueIdStringSeed);
        foreach (var key in context.Request.QueryString.AllKeys.OrderBy(k => k))
        {
            builder.Append(key);
            builder.Append(context.Request.QueryString.Get(key));
        }

        foreach (var tran in this.ImageTransforms)
        {
            builder.Append(tran.UniqueString);
        }

        return GetIdFromBytes(Encoding.ASCII.GetBytes(builder.ToString()));
    }

    private Image GetImageThroughTransforms(Image image)
    {
        try
        {
            return this.ImageTransforms.Aggregate(image, (current, tran) => tran.ProcessImage(current));
        }
        finally
        {
            image?.Dispose();
        }
    }

    // Clear the user image disk cache if userid is found in clear list and is within ClientCacheExpiration time.
    private bool ClearDiskImageCacheIfNecessary(int userId, int portalId, string cacheId)
    {
        var cacheKey = string.Format(CultureInfo.InvariantCulture, DataCache.UserIdListToClearDiskImageCacheKey, portalId);
        Dictionary<int, DateTime> userIds;
        if ((userIds = DataCache.GetCache<Dictionary<int, DateTime>>(cacheKey)) == null || !userIds.ContainsKey(userId))
        {
            return false;
        }

        this.ImageStore.ForcePurgeFromServerCache(cacheId);

        // The clear mechanism is performed for ClientCacheExpiration timespan so that all active clients clears the cache and don't see old data.
        if (!userIds.TryGetValue(userId, out var expiry) || DateTime.UtcNow <= expiry.Add(this.ClientCacheExpiration))
        {
            return true;
        }

        // Remove the userId from the clear list when timespan is > ClientCacheExpiration.
        userIds.Remove(userId);
        DataCache.SetCache(cacheKey, userIds);
        return true;
    }

    private Image GetImageThroughTransforms(byte[] buffer)
    {
        using var memoryStream = new MemoryStream(buffer);
        return this.GetImageThroughTransforms(Image.FromStream(memoryStream));
    }

    private void RenderImage(Image image, Stream outStream)
    {
        try
        {
            if (Equals(this.ContentType, ImageFormat.Gif))
            {
                var quantizer = new OctreeQuantizer(255, 8);
                using var quantized = quantizer.Quantize(image);
                quantized.Save(outStream, ImageFormat.Gif);
            }
            else
            {
                var eps = new EncoderParameters(1)
                {
                    Param = { [0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, this.ImageCompression) },
                };
                var ici = GetEncoderInfo(GetImageMimeType(this.ContentType));
                image?.Save(outStream, ici, eps);
            }
        }
        finally
        {
            image?.Dispose();
        }
    }
}
