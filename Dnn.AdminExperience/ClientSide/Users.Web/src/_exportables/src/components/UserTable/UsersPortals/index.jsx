import PropTypes from "prop-types";
import React, { Component } from "react";
import { connect } from "react-redux";
import Localization from "localization";
import PortalRow from "./PortalRow";
import "./style.less";
import { CommonUsersActions } from "../../../actions";
import utilities from "utils";
import Combobox from "react-widgets/Combobox";
import { GridCell, Pager, SvgIcons } from "@dnnsoftware/dnn-react-common";

class UsersPortals extends Component {
    constructor(props) {
        super(props);
        this.state = {
            portalSelectState: { portalId: -1, keyword: "" },
            currentPage: 0,
            pageSize: 10
        };
    }

    componentDidMount() {
        this.getPortals();
    }

    getPortals() {
        const { props, state } = this;

        let parameter = {
            userId: props.userDetails.userId,
            keyword: "",
            pageIndex: state.currentPage,
            pageSize: state.pageSize
        };
        props.dispatch(CommonUsersActions.getUserPortals(parameter));
    }

    getSuggestPortals() {
        const { props, state } = this;
        let keyword = state.portalSelectState.portalId >= 0 ? "" : state.portalSelectState.keyword;
        props.dispatch(CommonUsersActions.getSuggestPortals({
            userId: props.userDetails.userId,
            keyword: keyword,
            count: 10
        }));
    }

    onPortalSelectorChanged(item) {
        if (item.portalId || item.portalName) {
            return;
        }
        this.setState({ portalSelectState: { portalId: -1, keyword: item } }, () => {
            this.getSuggestPortals();
        });
    }

    onPortalSelectorSelected(item) {
        this.setState({ portalSelectState: { portalId: item.portalId, keyword: item.portalName } }, () => {
            this.getSuggestPortals();
        });
    }

    onPortalSelectorToggle() {
    }

    onAddPortal() {
        const { state, props } = this;
        let portalId = state.portalSelectState.portalId;
        if (portalId === -1 || portalId === undefined) {
            return;
        }
        props.dispatch(CommonUsersActions.saveUserPortal({
            portalId: portalId,
            userId: props.userDetails.userId
        }));
        this.setState({ portalSelectState: { portalId: -1, keyword: "" } });
    }

    onPageChanged(currentPage, pageSize) {
        let { state } = this;
        if (pageSize !== undefined && state.pageSize !== pageSize) {
            state.pageSize = pageSize;
        }
        state.currentPage = currentPage;
        this.setState({
            state
        });
        this.getPortals();
    }

    getPortalRows() {
        let userPortals = this.props.userPortals;
        let portalRows = userPortals.map((portal, index) => {
            return <PortalRow
                portalDetails={portal}
                displayName={this.props.userDetails.displayName}
                index={index}
                key={`portal_row_${index}`}>
            </PortalRow>;
        });
        return <div className="user-portal-body">{(userPortals.length > 0) ?
            portalRows :
            <div className="no-portals-row">{Localization.get("NoPortals")}</div>}
        </div>;
    }

    renderHeader() {
        const tableFields = [
            { name: "Portal", width: 65 },
            { name: "", width: 35 }
        ];
        let tableHeaders = tableFields.map((field, index) => {
            return <GridCell key={`grid_cell_${index}`} columnSize={field.width} style={{ fontWeight: "bolder" }}>
                {
                    field.name !== "" ?
                        <span>{Localization.get(field.name + ".Header")}</span>
                        : <div></div>
                }
            </GridCell>;
        });
        return <div className="user-portal-header-row">{tableHeaders}</div>;
    }

    renderPaging() {
        if (this.props.totalRecords > 0)
            return <Pager
                showStartEndButtons={false}
                showPageSizeOptions={false}
                numericCounters={0}
                summaryText={Localization.get("portalsSummaryText")}
                pageInfoText={Localization.get("portalsPageInfoText")}
                showPageInfo={true}
                pageSize={this.state.pageSize}
                totalRecords={this.props.totalRecords}
                onPageChanged={this.onPageChanged.bind(this)}
                culture={utilities.getCulture()}
            />;
    }

    render() {
        const { state } = this;
        /* eslint-disable react/no-danger */
        return <div className="userportals-form-form">
            <div className="header">
                <div className="header-title">{Localization.get("Portals.Title")}</div>
                <div className="add-box">
                    <span>
                        <Combobox suggest={false}
                            placeholder={Localization.get("AddPortalPlaceHolder")}
                            open={this.props.matchedPortals && this.props.matchedPortals.length > 0}
                            onToggle={this.onPortalSelectorToggle.bind(this)}
                            onChange={this.onPortalSelectorChanged.bind(this)}
                            onSelect={this.onPortalSelectorSelected.bind(this)}
                            data={this.props.matchedPortals}
                            value={state.portalSelectState.keyword}
                            valueField="portalId"
                            textField="portalName"/>
                        <div className="add-portal-button" onClick={this.onAddPortal.bind(this)}>
                            <div className={"extension-action"} title={Localization.get("Add")}><SvgIcons.AddIcon /></div>
                            {Localization.get("Add")}
                        </div>
                    </span>
                </div>
            </div>
            <div className="user-portals-list">
                {this.renderHeader()}
                {this.getPortalRows()}
            </div>
            <div className="user-portals-list-paging">
                {this.renderPaging()}
            </div>
        </div>;
    }
}
UsersPortals.propTypes = {
    dispatch: PropTypes.func.isRequired,
    userDetails: PropTypes.object.isRequired,
    userPortals: PropTypes.array.isRequired,
    totalRecords: PropTypes.number,
    matchedPortals: PropTypes.array
};
UsersPortals.defaultProps = {
    matchedPortals: []
};

function mapStateToProps(state) {
    return {
        matchedPortals: state.users.matchedPortals,
        userPortals: state.users.userPortals,
        totalRecords: state.users.userPortalsCount
    };
}

export default connect(mapStateToProps)(UsersPortals);
