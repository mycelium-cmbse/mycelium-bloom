// An app only shows what its tool gave it: no network, no file, and no script but its own.
const contentSecurityPolicy = "default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; img-src data:; font-src data:";

/**
 * Shows an MCP App in its frame and relays what it asks to Bloom.
 * @param {HTMLIFrameElement} frame The isolated frame of the app.
 * @param {string} html The page of the app.
 * @param {object} toolInput The arguments of the tool that the app shows.
 * @param {object} toolResult The result of the tool that the app shows.
 * @param {{invokeMethodAsync: Function}} component The McpAppFrame component of the app.
 * @param {Function} [loadLibrary] Loads the MCP Apps host library.
 * @returns {Promise<{dispose: Function}>} The app shown, to dispose with its component.
 */
export async function showApp(frame, html, toolInput, toolResult, component, loadLibrary = loadHostLibrary) {
    const { AppBridge, PostMessageTransport } = await loadLibrary();
    const capabilities = { serverTools: {}, updateModelContext: { text: {} }, message: { text: {} } };
    const bridge = new AppBridge(null, { name: "Mycelium Bloom", version: "1.0.0" }, capabilities, { hostContext: describeBloom() });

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
    const page = new DOMParser().parseFromString(html, "text/html");
    frame.title = page.title;
    frame.srcdoc = isolate(page);

    const themeObserver = new MutationObserver(() => bridge.setHostContext(describeBloom()));
    themeObserver.observe(document.documentElement, { attributeFilter: ["class"] });

    return {
        dispose() {
            themeObserver.disconnect();
            return bridge.close();
        }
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
 * @returns {object} The MCP Apps host context.
 */
function describeBloom() {
    const theme = document.documentElement.classList.contains("dark") ? "dark" : "light";

    return { theme, displayMode: "inline", availableDisplayModes: ["inline"] };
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
