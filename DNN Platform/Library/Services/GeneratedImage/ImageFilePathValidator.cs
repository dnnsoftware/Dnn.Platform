// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace DotNetNuke.Services.GeneratedImage
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Security;

    /// <summary>Resolves the file paths that the Image Handler is allowed to read from.</summary>
    internal class ImageFilePathValidator
    {
        private const string ResourcesExtension = ".resources";

        private static readonly char[] TrailingNameNoise = { ' ', '.' };

        private readonly Func<string, string> mapPath;
        private readonly IEnumerable<string> allowedFolders;

        /// <summary>Initializes a new instance of the <see cref="ImageFilePathValidator"/> class.</summary>
        /// <param name="mapPath">Maps a virtual path to the physical path it refers to.</param>
        /// <param name="allowedFolders">The virtual folders whose files may be served, including their subfolders.</param>
        public ImageFilePathValidator(Func<string, string> mapPath, IEnumerable<string> allowedFolders)
        {
            this.mapPath = mapPath;
            this.allowedFolders = allowedFolders;
        }

        /// <summary>Resolves a requested path to the physical file the Image Handler may read.</summary>
        /// <param name="requestedPath">The path as it was supplied in the request.</param>
        /// <param name="physicalPath">The resolved physical path when this method returns <see langword="true"/>, otherwise <see langword="null"/>.</param>
        /// <returns>A value indicating whether the requested path resolves to a file that may be served.</returns>
        internal bool TryResolvePath(string requestedPath, out string physicalPath)
        {
            physicalPath = null;

            if (string.IsNullOrWhiteSpace(requestedPath))
            {
                return false;
            }

            // The request is resolved once, here, and the caller uses the value this returns,
            // so that the path being checked and the path being read cannot differ.
            if (!this.TryGetFullPath(requestedPath.Trim(), out var fullPath))
            {
                return false;
            }

            // Uploads to a secure folder are stored with this extension so that they cannot be
            // downloaded directly, so they are never served. The resolved name is what gets
            // tested, which leaves nothing for trailing whitespace or dots in the request to do.
            var fileName = Path.GetFileName(fullPath).TrimEnd(TrailingNameNoise);
            if (fileName.EndsWith(ResourcesExtension, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            // A stream name would read a different file than the one named by the path.
            if (fileName.IndexOf(':') >= 0)
            {
                return false;
            }

            foreach (var allowedFolder in this.allowedFolders)
            {
                if (!this.TryGetFullPath(allowedFolder, out var allowedFullPath))
                {
                    continue;
                }

                // Comparing with the separator in place keeps a folder from also matching a
                // sibling whose name merely begins the same way.
                if (allowedFullPath[allowedFullPath.Length - 1] != Path.DirectorySeparatorChar)
                {
                    allowedFullPath += Path.DirectorySeparatorChar;
                }

                if (fullPath.StartsWith(allowedFullPath, StringComparison.OrdinalIgnoreCase))
                {
                    physicalPath = fullPath;
                    return true;
                }
            }

            return false;
        }

        private bool TryGetFullPath(string virtualPath, out string fullPath)
        {
            fullPath = null;

            try
            {
                var mappedPath = this.mapPath(virtualPath);
                if (string.IsNullOrEmpty(mappedPath))
                {
                    return false;
                }

                // Resolves the relative segments that mapping leaves in place, so that the
                // folder comparison is made against the path the file system will act on.
                fullPath = Path.GetFullPath(mappedPath);
                return !string.IsNullOrEmpty(fullPath);
            }
            catch (ArgumentException)
            {
                // A path the framework will not resolve is not a path we can serve. A path that
                // climbs out of the application makes MapPath itself throw, which the callers
                // already treat as a request they cannot answer.
                return false;
            }
            catch (NotSupportedException)
            {
                return false;
            }
            catch (PathTooLongException)
            {
                return false;
            }
            catch (SecurityException)
            {
                return false;
            }
        }
    }
}
