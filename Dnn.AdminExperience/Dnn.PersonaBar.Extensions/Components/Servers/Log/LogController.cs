// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace Dnn.PersonaBar.Servers.Components.Log
{
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;

    using DotNetNuke.Abstractions.Application;
    using DotNetNuke.Data;
    using DotNetNuke.Services.FileSystem;

    /// <inheritdoc cref="ILogController"/>
    public class LogController : ILogController
    {
        private readonly IApplicationStatusInfo applicationStatusInfo;
        private readonly DataProvider dataProvider;

        /// <summary>
        /// Initializes a new instance of the <see cref="LogController"/> class.
        /// </summary>
        /// <param name="applicationStatusInfo">The application status information.</param>
        /// <param name="dataProvider">The data provider.</param>
        public LogController(
            IApplicationStatusInfo applicationStatusInfo,
            DataProvider dataProvider)
        {
            this.applicationStatusInfo = applicationStatusInfo;
            this.dataProvider = dataProvider;
        }

        /// <inheritdoc/>
        public List<LogFile> GetLogFilesList()
        {
            var logPath = $@"{this.applicationStatusInfo.ApplicationMapPath}\portals\_default\logs";
            return GetLogList(logPath, "*.resources");
        }

        /// <inheritdoc/>
        public List<LogFile> GetUpgradeLogList()
        {
            var strProviderPath = this.dataProvider.GetProviderPath();
            return GetLogList(strProviderPath, "*.log.resources");
        }

        private static List<LogFile> GetLogList(string logPath, string searchPattern)
        {
            var fileSizeFormatProvider = new FileSizeFormatProvider();
            return (
                from file in new DirectoryInfo(logPath).EnumerateFiles(searchPattern)
                select new LogFile
                {
                    Name = file.Name,
                    LastWriteTimeUtc = file.LastWriteTimeUtc,
                    Size = string.Format(fileSizeFormatProvider, "{0:fs}", file.Length),
                    SizeInBytes = file.Length,
                })
                .ToList();
        }
    }
}
