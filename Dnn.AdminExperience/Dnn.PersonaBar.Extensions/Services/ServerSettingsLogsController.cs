// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace Dnn.PersonaBar.Servers.Services
{
    using System;
    using System.IO;
    using System.Net;
    using System.Net.Http;
    using System.Net.Http.Headers;
    using System.Text;
    using System.Threading.Tasks;
    using System.Web.Http;

    using Dnn.PersonaBar.Library;
    using Dnn.PersonaBar.Library.Attributes;
    using Dnn.PersonaBar.Servers.Components.Log;
    using DotNetNuke.Abstractions.Application;
    using DotNetNuke.Common;
    using DotNetNuke.Data;
    using DotNetNuke.Instrumentation;

    using Microsoft.Extensions.Logging;

    /// <summary>
    /// Provides host-level API endpoints for listing, previewing, and downloading server and upgrade log files.
    /// </summary>
    /// <remarks>Restricts access to host users and applies path validation, file availability checks, and
    /// safe streaming and preview behavior for log content.</remarks>
    [MenuPermission(Scope = ServiceScope.Host)]
    public class ServerSettingsLogsController : PersonaBarApiController
    {
        private const int MaxPreviewChars = 1024 * 1024;
        private static readonly ILogger Logger = DnnLoggingController.GetLogger<ServerSettingsLogsController>();
        private readonly ILogController logController;
        private readonly IApplicationStatusInfo applicationStatusInfo;

        /// <summary>
        /// Initializes a new instance of the <see cref="ServerSettingsLogsController"/> class.
        /// </summary>
        /// <param name="logController">The log controller.</param>
        /// <param name="applicationStatusInfo">The application status information.</param>
        public ServerSettingsLogsController(
            ILogController logController,
            IApplicationStatusInfo applicationStatusInfo)
        {
            this.logController = logController;
            this.applicationStatusInfo = applicationStatusInfo;
        }

        /// <summary>
        /// Retrieves the available server and upgrade log file lists.
        /// </summary>
        /// <returns>An <see cref="HttpResponseMessage"/> with HTTP 200 and a payload containing <c>Success</c>, <c>Results</c>
        /// (<c>LogList</c> and <c>UpgradeLogList</c>), and <c>TotalResults</c>; otherwise HTTP 500 with error details.</returns>
        [HttpGet]
        public HttpResponseMessage GetLogs()
        {
            try
            {
                var response = new
                {
                    Success = true,
                    Results = new
                    {
                        LogList = this.logController.GetLogFilesList(),
                        UpgradeLogList = this.logController.GetUpgradeLogList(),
                    },
                    TotalResults = 1,
                };
                return this.Request.CreateResponse(HttpStatusCode.OK, response);
            }
            catch (Exception exc)
            {
                Logger.ServerSettingsLogsControllerGetLogsException(exc);
                return this.Request.CreateErrorResponse(HttpStatusCode.InternalServerError, exc);
            }
        }

        /// <summary>
        /// Gets a server log file response for the specified file name.
        /// </summary>
        /// <param name="fileName">Name of the log file to retrieve.</param>
        /// <returns>An HTTP response message containing the requested server log file content.</returns>
        [HttpGet]
        public HttpResponseMessage GetLogFile(string fileName)
        {
            return this.GetServerLog(fileName, download: false);
        }

        /// <summary>
        /// Downloads a server log file.
        /// </summary>
        /// <param name="fileName">The name of the log file to download.</param>
        /// <returns>An HTTP response message containing the requested log file as a download.</returns>
        [HttpGet]
        public HttpResponseMessage DownloadLogFile(string fileName)
        {
            return this.GetServerLog(fileName, download: true);
        }

        /// <summary>
        /// Gets an HTTP response for the specified upgrade log file.
        /// </summary>
        /// <param name="logName">The name of the upgrade log file.</param>
        /// <returns>An <see cref="HttpResponseMessage"/> containing the requested upgrade log file content.</returns>
        [HttpGet]
        public HttpResponseMessage GetUpgradeLogFile(string logName)
        {
            return this.GetUpgradeLog(logName, download: false);
        }

        /// <summary>
        /// Downloads the specified upgrade log file.
        /// </summary>
        /// <param name="logName">Name of the upgrade log file to download.</param>
        /// <returns>An HTTP response message containing the requested upgrade log file as downloadable content.</returns>
        [HttpGet]
        public HttpResponseMessage DownloadUpgradeLogFile(string logName)
        {
            return this.GetUpgradeLog(logName, download: true);
        }

        private static bool IsLogUnavailable(IOException exception)
        {
            return exception is FileNotFoundException or DirectoryNotFoundException
                || (exception.HResult & 0xffff) is 32 or 33;
        }

        private static FileStream OpenLogFile(string path)
        {
            return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.Asynchronous | FileOptions.SequentialScan);
        }

        private static async Task CopyLogSnapshotAsync(Stream input, Stream output, long remaining)
        {
            using (output)
            {
                // Copy only the bytes present when the file was opened, even if it is still being written.
                var buffer = new byte[64 * 1024];
                while (remaining > 0)
                {
                    var count = await input.ReadAsync(buffer, 0, (int)Math.Min(buffer.Length, remaining));
                    if (count == 0)
                    {
                        break;
                    }

                    await output.WriteAsync(buffer, 0, count);
                    remaining -= count;
                }
            }
        }

        private string ResolveLogFilePath(string directory, string fileName, string extension)
        {
            if (string.IsNullOrEmpty(fileName) || fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
                || !fileName.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("Invalid log file name.");
            }

            var siteRoot = Path.GetFullPath(this.applicationStatusInfo.ApplicationMapPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var path = Path.GetFullPath(Path.Combine(directory, fileName));
            if (!path.StartsWith(siteRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("Invalid log file path.");
            }

            return path;
        }

        [NonAction]
        private HttpResponseMessage GetServerLog(string fileName, bool download)
        {
            try
            {
                var directory = Path.Combine(this.applicationStatusInfo.ApplicationMapPath, @"portals\_default\logs");
                var logFilePath = this.ResolveLogFilePath(directory, fileName, ".resources");
                return this.CreateLogFileResponse(logFilePath, download);
            }
            catch (ArgumentException)
            {
                return this.Request.CreateErrorResponse(HttpStatusCode.BadRequest, "Invalid log file name or path.");
            }
            catch (IOException exc) when (IsLogUnavailable(exc))
            {
                return this.CreateUnavailableResponse(exc);
            }
            catch (Exception exc)
            {
                Logger.ServerSettingsLogsControllerGetLogFileException(exc);
                return this.Request.CreateResponse(HttpStatusCode.InternalServerError);
            }
        }

        [NonAction]
        private HttpResponseMessage GetUpgradeLog(string logName, bool download)
        {
            try
            {
                var providerPath = DataProvider.Instance().GetProviderPath();
                var logFilePath = this.ResolveLogFilePath(providerPath, logName, ".log.resources");
                return this.CreateLogFileResponse(logFilePath, download);
            }
            catch (ArgumentException)
            {
                return this.Request.CreateErrorResponse(HttpStatusCode.BadRequest, "Invalid log file name or path.");
            }
            catch (IOException exc) when (IsLogUnavailable(exc))
            {
                return this.CreateUnavailableResponse(exc);
            }
            catch (Exception exc)
            {
                Logger.ServerSettingsLogsControllerGetUpgradeLogFileException(exc);
                return this.Request.CreateResponse(HttpStatusCode.InternalServerError);
            }
        }

        [NonAction]
        private HttpResponseMessage CreateUnavailableResponse(IOException exception)
        {
            return exception is FileNotFoundException or DirectoryNotFoundException
                ? this.Request.CreateResponse(HttpStatusCode.NotFound)
                : this.Request.CreateErrorResponse(HttpStatusCode.Conflict, "The log file is in use. Try again later.");
        }

        [NonAction]
        private HttpResponseMessage CreateLogFileResponse(string logFilePath, bool download)
        {
            if ((File.GetAttributes(logFilePath) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
            {
                return this.Request.CreateResponse(HttpStatusCode.NotFound);
            }

            var response = new HttpResponseMessage(HttpStatusCode.OK);
            response.Headers.CacheControl = new CacheControlHeaderValue { NoStore = true };
            response.Headers.Add("X-Content-Type-Options", "nosniff");

            if (download)
            {
                var disposition = new ContentDispositionHeaderValue("attachment") { FileNameStar = Path.GetFileName(logFilePath) };
                var stream = OpenLogFile(logFilePath);
                this.Request.RegisterForDispose(stream);
                var length = stream.Length;
                response.Content = new PushStreamContent(
                    (output, _, _) => CopyLogSnapshotAsync(stream, output, length),
                    "application/octet-stream");
                response.Content.Headers.ContentDisposition = disposition;
            }
            else
            {
                using var reader = new StreamReader(OpenLogFile(logFilePath));
                var buffer = new char[MaxPreviewChars + 1];
                var count = reader.ReadBlock(buffer, 0, buffer.Length);
                if (count > MaxPreviewChars)
                {
                    count = char.IsHighSurrogate(buffer[MaxPreviewChars - 1]) ? MaxPreviewChars - 1 : MaxPreviewChars;
                    response.Headers.Add("X-Log-Preview-Truncated", "true");
                }

                response.Content = new StringContent(new string(buffer, 0, count), Encoding.UTF8, "text/plain");
            }

            return response;
        }
    }
}
