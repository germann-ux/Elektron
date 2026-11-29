const workspaceKey = `electrostatics.workspace.v1:${new URL(document.baseURI).pathname}`;

function failure(error) {
    if (error?.name === "QuotaExceededError" || error?.name === "NS_ERROR_DOM_QUOTA_REACHED") {
        return { status: "quota" };
    }
    if (error?.name === "SecurityError" || error?.name === "NotAllowedError") {
        return { status: "unavailable" };
    }
    return { status: "error" };
}

export function read() {
    try {
        return { status: "ok", value: globalThis.localStorage.getItem(workspaceKey) };
    } catch (error) {
        return failure(error);
    }
}

export async function tryWrite(expected, value) {
    try {
        if (!navigator.locks) {
            return { status: "unavailable" };
        }
        return await navigator.locks.request(workspaceKey, () => {
            const storage = globalThis.localStorage;
            if (storage.getItem(workspaceKey) !== expected) {
                return { status: "conflict" };
            }
            storage.setItem(workspaceKey, value);
            return { status: "ok" };
        });
    } catch (error) {
        return failure(error);
    }
}
