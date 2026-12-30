import React, { Component } from "react";
import PropTypes from "prop-types";
import Localization from "../../localization";
import { connect } from "react-redux";
import { bindActionCreators } from "redux";
import { Button, SvgIcons } from "@dnnsoftware/dnn-react-common";
import LogsTabActions from "../../actions/logsTab";
import logsTabService from "../../services/logsTabService";
import utils from "../../utils";

import "./tabs.less";

const largeLogBytes = 1024 * 1024;

const PreviewPhase = Object.freeze({
    Idle: "idle",
    Warning: "warning",
    Loading: "loading",
    Ready: "ready",
    Error: "error"
});

const CopyStatus = Object.freeze({
    Idle: "idle",
    Copied: "copied",
    Failed: "failed"
});

class Logs extends Component {
    state = { log: null, phase: PreviewPhase.Idle, text: "", truncated: false, copyStatus: CopyStatus.Idle };
    dialog = React.createRef();
    request = null;

    componentDidMount() {
        if (this.props.logs.length > 0) {
            return;
        }
        this.props.onRetrieveLogsServerInfo();
    }

    UNSAFE_componentWillReceiveProps(newProps) {
        if (this.props.errorMessage !== newProps.errorMessage && newProps.errorMessage) {
            utils.notifyError(newProps.errorMessage);
        }
    }

    componentWillUnmount() {
        this.request?.abort();
        this.request = null;
    }

    open = log => {
        const warn = log.sizeInBytes > largeLogBytes;
        this.setState({ log, phase: warn ? PreviewPhase.Warning : PreviewPhase.Loading, text: "", truncated: false, copyStatus: CopyStatus.Idle }, () => {
            this.dialog.current.showModal();
            if (!warn) {
                this.load(log);
            }
        });
    };

    load = async log => {
        const request = new AbortController();
        this.request = request;
        this.setState({ phase: PreviewPhase.Loading });
        try {
            const { text, truncated } = await logsTabService.getLog(log, request.signal);
            if (this.request === request) {
                this.setState({ phase: PreviewPhase.Ready, text, truncated });
            }
        } catch (error) {
            if (this.request === request) {
                this.setState({ phase: PreviewPhase.Error, locked: error.status === 409 });
            }
        }
    };

    close = () => {
        this.request?.abort();
        this.request = null;
        this.dialog.current.close();
        this.setState({ log: null, text: "", phase: PreviewPhase.Idle, copyStatus: CopyStatus.Idle });
    };

    copy = async () => {
        const request = this.request;
        let copyStatus;
        try {
            await navigator.clipboard.writeText(this.state.text);
            copyStatus = CopyStatus.Copied;
        } catch {
            copyStatus = CopyStatus.Failed;
        }
        if (this.request === request) {
            this.setState({ copyStatus });
        }
    };

    render() {
        const { log, phase, text, truncated, copyStatus, locked } = this.state;
        const view = Localization.get("Logs_View");
        const download = Localization.get("Logs_Download");
        const copy = Localization.get("Logs_Copy");
        const close = Localization.get("Logs_Close");

        return (
            <div className="dnn-servers-info-panel-big logsTab">
                <div className="logContainer">
                    <div className="logContainerBox">
                        <table className="log-file-table">
                            <thead>
                                <tr>
                                    <th scope="col">{Localization.get("Logs_Type.Header")}</th>
                                    <th scope="col">{Localization.get("Logs_Name.Header")}</th>
                                    <th scope="col">{Localization.get("Logs_Date.Header")}</th>
                                    <th scope="col">{Localization.get("Logs_Size.Header")}</th>
                                    <th scope="col">{Localization.get("Logs_Actions")}</th>
                                </tr>
                            </thead>
                            <tbody>
                                {this.props.logs.map(file => (
                                    <tr key={`${file.upgradeLog}:${file.name}`}>
                                        <td>{Localization.get(file.upgradeLog ? "Logs_UpgradeLog" : "Logs_ServerLog")}</td>
                                        <th scope="row">{file.name}</th>
                                        <td>{utils.formatDateAndTime(file.lastWriteTimeUtc)}</td>
                                        <td>{file.size}</td>
                                        <td>
                                            <div className="log-file-actions">
                                                <button type="button" title={view} aria-label={`${view}: ${file.name}`} onClick={() => this.open(file)}>
                                                    <span aria-hidden="true"><SvgIcons.EyeIcon /></span>
                                                </button>
                                                <a href={logsTabService.getDownloadUrl(file)} target="_blank" rel="noopener" title={download} aria-label={`${download}: ${file.name}`}>
                                                    <span aria-hidden="true"><SvgIcons.DownloadIcon /></span>
                                                </a>
                                            </div>
                                        </td>
                                    </tr>
                                ))}
                            </tbody>
                        </table>
                    </div>
                </div>
                <dialog className="log-preview-dialog" ref={this.dialog} aria-labelledby="servers-log-preview-title"
                    onCancel={event => { event.preventDefault(); this.close(); }}>
                    <header className="log-preview-header">
                        <h2 id="servers-log-preview-title">{log?.name}</h2>
                        <div className="log-file-actions">
                            {phase === PreviewPhase.Ready && <button type="button" title={copy} aria-label={copy} onClick={this.copy}>
                                <span aria-hidden="true"><SvgIcons.TreeCopy /></span>
                            </button>}
                            {log && <a href={logsTabService.getDownloadUrl(log)} target="_blank" rel="noopener" title={download} aria-label={download}>
                                <span aria-hidden="true"><SvgIcons.DownloadIcon /></span>
                            </a>}
                            <button type="button" title={close} aria-label={close} onClick={this.close}>
                                <span aria-hidden="true"><SvgIcons.XIcon /></span>
                            </button>
                        </div>
                    </header>
                    <div className="log-preview-copy-status" role="status">{copyStatus !== CopyStatus.Idle && Localization.get(copyStatus === CopyStatus.Copied ? "Logs_Copied" : "Logs_CopyFailed")}</div>
                    <div className="log-preview-body">
                        {phase === PreviewPhase.Warning && <>
                            <p className="log-preview-warning">{Localization.get("Logs_LargeFileWarning")}</p>
                            <Button type="secondary" onClick={() => this.load(log)}>{Localization.get("Logs_ViewAnyway")}</Button>
                        </>}
                        {phase === PreviewPhase.Loading && <p role="status">{Localization.get("Logs_Loading")}</p>}
                        {phase === PreviewPhase.Error && <p role="alert">{Localization.get(locked ? "Logs_FileInUse" : "errorMessageLoadingLog")}</p>}
                        {phase === PreviewPhase.Ready && <>
                            {truncated && <p>{Localization.get("Logs_PartialPreview")}</p>}
                            <pre tabIndex={0} aria-label={Localization.get("Logs_Preview")}>{text}</pre>
                        </>}
                    </div>
                </dialog>
            </div>
        );
    }
}

Logs.propTypes = {
    logs: PropTypes.arrayOf(PropTypes.object),
    errorMessage: PropTypes.string,
    onRetrieveLogsServerInfo: PropTypes.func.isRequired
};

function mapStateToProps(state) {
    return {
        logs: state.logsTab.logs,
        errorMessage: state.logsTab.errorMessage
    };
}

function mapDispatchToProps(dispatch) {
    return {
        ...bindActionCreators({
            onRetrieveLogsServerInfo: LogsTabActions.loadLogsServerInfo
        }, dispatch)
    };
}

export default connect(mapStateToProps, mapDispatchToProps)(Logs);
