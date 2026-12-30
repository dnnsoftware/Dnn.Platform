// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace Dnn.PersonaBar.Servers.Components.Log
{
    using System.Collections.Generic;

    /// <summary>
    /// Provides methods to retrieve metadata for portal and upgrade log files.
    /// </summary>
    /// <remarks>Enumerates log files from the default portal logs directory and the data provider path, and
    /// returns each file name, last write time, and size information.</remarks>
    public interface ILogController
    {
        /// <summary>
        /// Gets resource log files from the default portal logs directory.
        /// </summary>
        /// <remarks>Searches under <c>{ApplicationMapPath}\portals\_default\logs</c>.</remarks>
        /// <returns>A list of <see cref="LogFile"/> entries for files that match the <c>*.resources</c> pattern.</returns>
        List<LogFile> GetLogFilesList();

        /// <summary>
        /// Gets the upgrade log files from the configured data provider path.
        /// </summary>
        /// <returns>A list of <see cref="LogFile"/> entries for files that match the "*.log.resources" pattern.</returns>
        List<LogFile> GetUpgradeLogList();
    }
}
