import PropTypes from "prop-types";
import React, { Component } from "react";
import { connect } from "react-redux";
import "./style.less";
import utilities from "utils";
import Localization from "localization";
import { CommonUsersActions } from "../../../../actions";
import { formatString } from "../../../../helpers";
import { GridCell, SvgIcons } from "@dnnsoftware/dnn-react-common";

class PortalRow extends Component {
    onDeleteClick(userPortal) {
        const { props } = this;
        utilities.confirm(
            formatString(Localization.get("DeletePortal.Confirm"), userPortal.portalName, props.displayName),
            Localization.get("Delete"),
            Localization.get("Cancel"),
            () => {
                props.dispatch(CommonUsersActions.removeUserPortal(userPortal));
            });
    }

    /* eslint-disable react/no-danger */
    render() {
        const { props } = this;
        let deleteAction = props.portalDetails.allowDelete ?
            <a className={"extension-action"} onClick={this.onDeleteClick.bind(this, props.portalDetails)}><SvgIcons.XIcon /></a>
            : null;
        return (
            <div className="user-portal-row">
                <GridCell title={props.portalDetails.portalName} columnSize={65}>
                    {props.portalDetails.portalName}
                </GridCell>
                <GridCell columnSize={35}>
                    <div className="actions">
                        {deleteAction}
                    </div>
                </GridCell>
            </div>
        );
    }
}
PortalRow.propTypes = {
    dispatch: PropTypes.func.isRequired,
    portalDetails: PropTypes.object.isRequired,
    displayName: PropTypes.string,
    index: PropTypes.number
};
function mapStateToProps() {
    return {};
}

export default connect(mapStateToProps)(PortalRow);
