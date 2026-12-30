import * as dayjs from "dayjs";
import serviceFramework from "./serviceFramework";
import utils from "../utils";

const getLogs = function () {
    return serviceFramework
        .get("ServerSettingsLogs", "GetLogs")
        .then(response => {
            const logList = response.Results.LogList.map(
                ({ Name, LastWriteTimeUtc, Size, SizeInBytes }) => {
                    return {
                        name: Name,
                        lastWriteTimeUtc: LastWriteTimeUtc,
                        size: Size,
                        sizeInBytes: SizeInBytes,
                        upgradeLog: false
                    };
                });
            
            const upgradeLogList = response.Results.UpgradeLogList.map(
                ({ Name, LastWriteTimeUtc, Size, SizeInBytes }) => {
                    return {
                        name: Name,
                        lastWriteTimeUtc: LastWriteTimeUtc,
                        size: Size,
                        sizeInBytes: SizeInBytes,
                        upgradeLog: true
                    };
                });
            
            return logList
                .concat(upgradeLogList)
                .sort((a, b) => dayjs(b.lastWriteTimeUtc) - dayjs(a.lastWriteTimeUtc));
        });
};

function getLogUrl(log, download) {
    const sf = utils.getServiceFramework();
    const action = `${download ? "Download" : "Get"}${log.upgradeLog ? "UpgradeLogFile" : "LogFile"}`;
    const key = log.upgradeLog ? "logName" : "fileName";
    return `${sf.getSiteRoot()}API/PersonaBar/ServerSettingsLogs/${action}?${key}=${encodeURIComponent(log.name)}`;
}

async function getLog(log, signal) {
    const headers = new Headers({ Accept: "text/plain" });
    utils.getServiceFramework().setHeaders({ setRequestHeader: (name, value) => headers.set(name, value) });
    const response = await fetch(getLogUrl(log, false), { headers, signal });
    if (!response.ok || response.headers.get("Content-Type")?.split(";")[0] !== "text/plain") {
        const error = new Error("Log preview unavailable.");
        error.status = response.status;
        throw error;
    }

    return {
        text: await response.text(),
        truncated: response.headers.get("X-Log-Preview-Truncated") === "true"
    };
}

export default { getLogs, getLog, getDownloadUrl: log => getLogUrl(log, true) };
