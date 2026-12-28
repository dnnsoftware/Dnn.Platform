// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
// See the LICENSE file in the project root for more information

namespace Dnn.PersonaBar.Users.Components.Prompt.Commands
{
    using Dnn.PersonaBar.Library.Prompt;
    using Dnn.PersonaBar.Library.Prompt.Attributes;
    using Dnn.PersonaBar.Library.Prompt.Models;
    using DotNetNuke.Entities.Portals;
    using DotNetNuke.Entities.Users;
    using DotNetNuke.Security.Mfa;

    [ConsoleCommand("reset-mfa", Constants.UsersCategory, "Prompt_ResetMfa_Description")]
    public class ResetMfa : ConsoleCommandBase
    {
        [FlagParameter("id", "Prompt_ResetMfa_FlagId", "Integer", true)]
        private const string FlagId = "id";

        private readonly IUserValidator userValidator;
        private readonly IMfaController mfaController;

        /// <summary>Initializes a new instance of the <see cref="ResetMfa"/> class.</summary>
        /// <param name="mfaController">The MFA controller.</param>
        public ResetMfa(IMfaController mfaController)
            : this(new UserValidator(), mfaController)
        {
        }

        /// <summary>Initializes a new instance of the <see cref="ResetMfa"/> class.</summary>
        /// <param name="userValidator">The user validator.</param>
        /// <param name="mfaController">The MFA controller.</param>
        public ResetMfa(IUserValidator userValidator, IMfaController mfaController)
        {
            this.mfaController = mfaController;
            this.userValidator = userValidator;
        }

        /// <inheritdoc />
        public override string LocalResourceFile => Constants.LocalResourcesFile;

        private int? UserId { get; set; }

        /// <inheritdoc />
        public override void Init(string[] args, PortalSettings portalSettings, UserInfo userInfo, int activeTabId)
        {
            this.UserId = this.GetFlagValue(FlagId, "User Id", -1, true, true, true);
        }

        /// <inheritdoc />
        public override ConsoleResultModel Run()
        {
            ConsoleErrorResultModel errorResultModel;
            UserInfo userInfo;

            if (
                (errorResultModel = this.userValidator.ValidateUser(
                    this.UserId,
                    this.PortalSettings,
                    this.User,
                    out userInfo)) != null)
            {
                return errorResultModel;
            }

            this.mfaController.Reset(userInfo.UserID);
            return new ConsoleResultModel(this.LocalizeString("Prompt_MfaReset")) { Records = 1 };
        }
    }
}
