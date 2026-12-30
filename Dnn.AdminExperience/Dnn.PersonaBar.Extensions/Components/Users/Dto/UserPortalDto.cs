// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace Dnn.PersonaBar.Users.Components.Dto
{
    using System.Runtime.Serialization;

    using DotNetNuke.Entities.Portals;

    [DataContract]
    public class UserPortalDto
    {
        [DataMember(Name = "userId")]
        public int UserId { get; set; }

        [DataMember(Name = "portalId")]
        public int PortalId { get; set; }

        [DataMember(Name = "portalName")]
        public string PortalName { get; set; }

        [DataMember(Name = "allowDelete")]
        public bool AllowDelete { get; set; }

        public static UserPortalDto FromPortalInfo(int userId, PortalInfo portal, bool allowDelete = true)
        {
            if (portal == null)
            {
                return null;
            }

            return new UserPortalDto
            {
                UserId = userId,
                PortalId = portal.PortalID,
                PortalName = portal.PortalName,
                AllowDelete = allowDelete,
            };
        }
    }
}
