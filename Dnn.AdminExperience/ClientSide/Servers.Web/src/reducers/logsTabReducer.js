import {logsTab as ActionTypes}  from "../constants/actionTypes";

export default function webTabReducer(state = {
    logs: [],
    errorMessage: ""
}, action) {
    switch (action.type) {
        case ActionTypes.LOAD_LOGS_TAB:
            return { ...state,
                logs: [],
                errorMessage: ""
            };
        case ActionTypes.LOADED_LOGS_TAB:
            return { ...state,
                logs: action.payload.logs,
                errorMessage: ""
            };
        case ActionTypes.ERROR_LOADING_LOGS_TAB:
            return { ...state,
                logs: [],
                errorMessage:  action.payload.errorMessage
            };
        default:
            return state;     
    }
}