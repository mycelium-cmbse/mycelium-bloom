// An opened app covers the content of the workspace and its side panel, between the header and the status bar: the regions
// of the WorkspaceShell organism, which names them.
import { workspaceRegions } from "../../Organisms/WorkspaceShell/WorkspaceShell.razor.js";

// An app only shows what its tool gave it: no network, no file, and no script but its own.
const contentSecurityPolicy = "default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; img-src data:; font-src data:";

/**
 * Shows an MCP App in its frame and relays what it asks to Bloom.
 * @param {HTMLElement} page The page of the app, which holds its frame and covers the workspace content once a folded app is opened.
 * @param {HTMLIFrameElement} frame The isolated frame of the app.
 * @param {string} html The page of the app.
 * @param {object} toolInput The arguments of the tool that the app shows.
 * @param {object} toolResult The result of the tool that the app shows.
 * @param {{invokeMethodAsync: Function}} component The McpAppFrame component of the app.
 * @param {Function} [loadLibrary] Loads the MCP Apps host library.
 * @returns {Promise<{open: Function, close: Function, dispose: Function}>} The app shown, to dispose with its component.
 */
export async function showApp(page, frame, html, toolInput, toolResult, component, loadLibrary = loadHostLibrary) {
    const { AppBridge, PostMessageTransport } = await loadLibrary();
    const capabilities = { serverTools: {}, updateModelContext: { text: {} }, message: { text: {} } };

    // An opened page goes over the workspace in the top layer of the browser, which keeps the frame where it is in the
    // document: a frame that moves loads its app again.
    const canOpen = typeof page.showPopover === "function";

    // The display mode of the app, and the requests for the full screen that wait until the user opens the app.
    let displayMode = "inline";
    const fullscreenRequests = [];
    const bridge = new AppBridge(null, { name: "Mycelium Bloom", version: "1.0.0" }, capabilities, { hostContext: describeBloom(displayMode, canOpen) });
    const setDisplayMode = mode => {
        displayMode = mode;
        bridge.setHostContext(describeBloom(displayMode, canOpen));
        if (mode === "fullscreen") {
            fullscreenRequests.splice(0).forEach(resolve => resolve({ mode }));
        }
    };

    // The page follows the workspace while it is open, as when the navigation folds or the window changes size.
    let placement = null;
    const closeOnEscape = event => {
        if (event.key === "Escape") {
            close();
        }
    };
    // The focus stays in the page while it is open: what the page covers is hidden from the user. The keys typed in the app
    // never reach Bloom, so the page takes back the focus once it has left: Tab from the bar goes on to the app, and
    // Shift+Tab from the app goes back to the bar.
    const backButton = () => page.querySelector(".mb-mcp-app-frame__back");
    const keepFocus = ({ target, relatedTarget }) => {
        if (placement.covers(target)) {
            const isFromBar = page.contains(relatedTarget) && relatedTarget !== frame;
            (isFromBar ? frame : backButton())?.focus();
        }
    };
    const open = () => {
        if (!canOpen || displayMode === "fullscreen") {
            return;
        }

        page.showPopover();
        placement = followWorkspace(page);
        document.addEventListener("keydown", closeOnEscape);
        document.addEventListener("focusin", keepFocus);
        setDisplayMode("fullscreen");
        backButton()?.focus();
    };
    const close = () => {
        if (displayMode !== "fullscreen") {
            return;
        }

        placement.disconnect();
        document.removeEventListener("keydown", closeOnEscape);
        document.removeEventListener("focusin", keepFocus);
        page.hidePopover();
        setDisplayMode("inline");
        // Its card, right after the page.
        page.nextElementSibling?.focus();
    };

    bridge.oncalltool = ({ name, arguments: toolArguments }) => component.invokeMethodAsync("CallToolAsync", name, toStream(JSON.stringify(toolArguments ?? {})));
    bridge.onupdatemodelcontext = async ({ content }) => {
        await component.invokeMethodAsync("UpdateContextAsync", toStream(toText(content)));
        return {};
    };
    // The app is answered as soon as Bloom has its message, not once Hypha has answered it.
    bridge.onmessage = async ({ content }) => {
        const isSent = await component.invokeMethodAsync("SendMessageAsync", toStream(toText(content)));
        return isSent ? {} : { isError: true };
    };
    // An app that asks for the full screen folds into a card of the conversation: it covers the workspace content once the
    // user opens the card. Its Back button asks for the conversation again.
    bridge.onrequestdisplaymode = async ({ mode }) => {
        if (mode === "fullscreen" && displayMode !== "fullscreen" && canOpen) {
            await component.invokeMethodAsync("FoldAsync", frame.title);
            return new Promise(resolve => fullscreenRequests.push(resolve));
        }

        if (mode === "inline") {
            close();
        }

        return { mode: displayMode };
    };
    bridge.addEventListener("sizechange", ({ height }) => {
        // An app has no height while the panel is hidden: it keeps the one it had.
        if (height > 0) {
            frame.style.height = `${height}px`;
        }
    });
    bridge.addEventListener("initialized", () => {
        bridge.sendToolInput({ arguments: toolInput });
        bridge.sendToolResult(toolResult);
    });

    // The app speaks first, as soon as its page is loaded.
    await bridge.connect(new PostMessageTransport(frame.contentWindow, frame.contentWindow));
    const appDocument = new DOMParser().parseFromString(html, "text/html");
    frame.title = appDocument.title;
    frame.srcdoc = isolate(appDocument);

    const themeObserver = new MutationObserver(() => bridge.setHostContext(describeBloom(displayMode, canOpen)));
    themeObserver.observe(document.documentElement, { attributeFilter: ["class"] });

    return {
        /** Shows a folded app over the workspace content, in the state the user left it. */
        open,
        /** Folds an opened app back into its card. */
        close,
        dispose() {
            themeObserver.disconnect();
            placement?.disconnect();
            document.removeEventListener("keydown", closeOnEscape);
            document.removeEventListener("focusin", keepFocus);
            return bridge.close();
        }
    };
}

/**
 * Places an opened page over the workspace content and its side panel, and keeps it there while their size changes.
 * @param {HTMLElement} page The opened page of an app.
 * @returns {{covers: Function, disconnect: Function}} What tells whether the page covers an element, and what stops following
 * the workspace once the page is closed.
 */
function followWorkspace(page) {
    const body = page.closest(workspaceRegions.body);
    const content = body?.querySelector(`:scope > ${workspaceRegions.main}`);
    const navigation = body?.querySelector(`:scope > ${workspaceRegions.leftPanel}`);
    const place = () => {
        const area = body?.getBoundingClientRect() ?? { top: 0, left: 0, right: window.innerWidth, height: window.innerHeight };
        const contentArea = content?.getBoundingClientRect();
        // A narrow workspace shows the side panel in place of the content: the page covers the panel.
        const left = contentArea?.width > 0 ? contentArea.left : area.left;

        Object.assign(page.style, { top: `${area.top}px`, left: `${left}px`, width: `${area.right - left}px`, height: `${area.height}px` });
    };
    const observer = new ResizeObserver(place);

    place();
    [body, content].filter(Boolean).forEach(region => observer.observe(region));

    return {
        // All the workspace but its navigation, or the whole window outside a workspace.
        covers: element => !page.contains(element) && (!body || (body.contains(element) && !navigation?.contains(element))),
        disconnect: () => observer.disconnect()
    };
}

/**
 * Loads the MCP Apps host library, once for all the apps.
 * @returns {Promise<object>} The module of the library.
 */
function loadHostLibrary() {
    return import(new URL("lib/ext-apps/app-bridge.min.js", document.baseURI).href);
}

/**
 * Describes how Bloom shows the app.
 * @param {string} displayMode The display mode of the app: inline, or fullscreen once it covers the workspace content.
 * @param {boolean} canOpen Whether the browser can show the page of the app over the workspace.
 * @returns {object} The MCP Apps host context.
 */
function describeBloom(displayMode, canOpen) {
    const theme = document.documentElement.classList.contains("dark") ? "dark" : "light";
    const availableDisplayModes = canOpen ? ["inline", "fullscreen"] : ["inline"];

    return { theme, displayMode, availableDisplayModes };
}

/**
 * Adds the content security policy at the start of the page of an app, before anything that it loads.
 * @param {Document} page The page of the app.
 * @returns {string} The HTML of the page.
 */
function isolate(page) {
    const policy = page.createElement("meta");
    policy.httpEquiv = "Content-Security-Policy";
    policy.content = contentSecurityPolicy;
    page.head.prepend(policy);

    return `<!doctype html>${page.documentElement.outerHTML}`;
}

/**
 * Joins the text blocks of what an app sends; Bloom declares no other kind of block.
 * @param {Array<{type: string, text?: string}>} [content] The content blocks.
 * @returns {string} The text.
 */
function toText(content) {
    return (content ?? []).filter(block => block.type === "text").map(block => block.text).join("\n");
}

/**
 * Sends a text to Bloom as a stream: the circuit refuses a message of more than 32 KB.
 * @param {string} text The text to send.
 * @returns {object} The stream reference that .NET reads.
 */
function toStream(text) {
    return DotNet.createJSStreamReference(new TextEncoder().encode(text));
}
