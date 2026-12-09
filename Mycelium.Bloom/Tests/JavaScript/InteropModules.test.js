import assert from "node:assert/strict";
import { afterEach, before, beforeEach, mock, test } from "node:test";

import { JSDOM } from "jsdom";
import { create as createWorkspaceShell } from "../../Components/UI/Organisms/WorkspaceShell/WorkspaceShell.razor.js";

import {
    clearSearchInputValue,
    disposeEmptySpaceGuard,
    disposeSearchShortcut,
    registerEmptySpaceGuard,
    registerSearchShortcut
} from "../../Components/UI/Atoms/SearchInput/SearchInput.razor.js";
import {
    disposeSelectCompatibility,
    registerSelectCompatibility
} from "../../Components/UI/Atoms/SelectInput/SelectInput.razor.js";
import {
    capturePointer,
    focusElementById,
    registerKeydownGuards,
    releasePointer,
    unregisterKeydownGuards
} from "../../Components/UI/Organisms/EditorWorkspace/EditorWorkspace.razor.js";

import { registerTree, disposeTree, scrollInspectionIntoView } from "../../Components/UI/Organisms/ProjectBrowser/ProjectBrowser.razor.js";

import { observeTrail, stopObserving } from "../../Components/UI/Organisms/DetailsPanel/InspectionTrail.razor.js";

import { showApp } from "../../Components/UI/Molecules/McpAppFrame/McpAppFrame.razor.js";

import { followAnswers } from "../../Components/UI/Organisms/HyphaPanel/HyphaPanel.razor.js";

let dom;
let animationFrameQueue;
let nextAnimationFrameId;
let initializeErrorRecovery;
let diagramFrames;

const searchRegistrationIds = new Set();
const emptySpaceRegistrationIds = new Set();
const selectRegistrationIds = new Set();
const workspaceGuardIds = new Set();
const originalAbortController = globalThis.AbortController;

before(async () => {
    const bootstrap = new JSDOM("<!doctype html><html><body></body></html>");
    globalThis.document = bootstrap.window.document;
    globalThis.window = bootstrap.window;
    ({ initializeErrorRecovery } = await import("../../Components/UI/Molecules/ApplicationErrorState/ApplicationErrorState.razor.js"));
    bootstrap.window.close();
    delete globalThis.document;
    delete globalThis.window;
});

beforeEach(() => {
    dom = new JSDOM("<!doctype html><html><body></body></html>", {
        pretendToBeVisual: true,
        url: "https://bloom.test/"
    });
    animationFrameQueue = [];
    nextAnimationFrameId = 1;
    diagramFrames = undefined;

    globalThis.window = dom.window;
    globalThis.document = dom.window.document;
    globalThis.Element = dom.window.Element;
    globalThis.HTMLElement = dom.window.HTMLElement;
    globalThis.HTMLInputElement = dom.window.HTMLInputElement;
    globalThis.InputEvent = dom.window.InputEvent;
    globalThis.MutationObserver = dom.window.MutationObserver;
    globalThis.getComputedStyle = dom.window.getComputedStyle.bind(dom.window);
    globalThis.requestAnimationFrame = callback => {
        animationFrameQueue.push(callback);
        return nextAnimationFrameId++;
    };
});

afterEach(() => {
    for (const registrationId of emptySpaceRegistrationIds) {
        disposeEmptySpaceGuard(registrationId);
    }

    for (const registrationId of searchRegistrationIds) {
        disposeSearchShortcut(registrationId);
    }

    for (const registrationId of selectRegistrationIds) {
        disposeSelectCompatibility(registrationId);
    }

    for (const workspaceId of workspaceGuardIds) {
        unregisterKeydownGuards(workspaceId);
    }

    emptySpaceRegistrationIds.clear();
    searchRegistrationIds.clear();
    selectRegistrationIds.clear();
    workspaceGuardIds.clear();
    mock.restoreAll();
    dom.window.close();

    delete globalThis.window;
    delete globalThis.document;
    delete globalThis.Element;
    delete globalThis.HTMLElement;
    delete globalThis.HTMLInputElement;
    delete globalThis.InputEvent;
    delete globalThis.MutationObserver;
    delete globalThis.getComputedStyle;
    delete globalThis.requestAnimationFrame;
    delete globalThis.ResizeObserver;
    delete globalThis.DOMParser;
    delete globalThis.DotNet;
    globalThis.AbortController = originalAbortController;
});

function createResizableShell({ deferRender = false } = {}) {
    document.body.innerHTML = `<section><div class="mb-workspace-shell__body" style="display:grid">
        <aside class="mb-workspace-shell__left-panel"></aside>
        <div class="mb-workspace-shell__main" tabindex="-1" data-narrow-active="true"></div>
        <div class="mb-workspace-shell__right-splitter" tabindex="0"></div>
        <aside class="mb-workspace-shell__right-panel" tabindex="-1"></aside>
    </div></section>`;
    globalThis.AbortController = window.AbortController;
    let observer;
    globalThis.ResizeObserver = class {
        constructor(callback) { this.callback = callback; observer = this; }
        observe() {}
        unobserve() {}
        disconnect() { this.disconnected = true; }
    };
    const root = document.querySelector('section');
    const body = root.firstElementChild;
    const handle = root.querySelector('.mb-workspace-shell__right-splitter');
    const panel = root.querySelector('.mb-workspace-shell__right-panel');
    let available = 1000;
    Object.defineProperty(body, 'clientWidth', { get: () => available });
    root.querySelector('.mb-workspace-shell__left-panel').getBoundingClientRect = () => ({ width: 56 });
    handle.getBoundingClientRect = () => ({ width: 4 });
    panel.getBoundingClientRect = () => ({ width: Number.parseFloat(body.style.getPropertyValue('--workspace-shell-effective-right-width')) || 380 });
    const captures = new Set();
    handle.setPointerCapture = id => captures.add(id);
    handle.hasPointerCapture = id => captures.has(id);
    handle.releasePointerCapture = id => captures.delete(id);
    const changes = [];
    let complete;
    const committed = new Promise(resolve => { complete = resolve; });
    const interaction = createWorkspaceShell(root, {
        async invokeMethodAsync(method, width) {
            assert.equal(method, 'CommitRightPanelWidth');
            changes.push(width);
            if (!deferRender) interaction.update(width, 260, 600, 320, null);
            complete();
        }
    });
    interaction.update(380, 260, 600, 320, null);
    return { body, handle, captures, changes, committed, observer, interaction,
        resize(width) { available = width; observer.callback(); },
        pointer(type, x) {
            const event = new window.Event(type, { bubbles: true, cancelable: true });
            Object.assign(event, { button: 0, isPrimary: true, pointerId: 17, clientX: x });
            handle.dispatchEvent(event);
        }
    };
}

test('workspace right splitter bounds geometry without overwriting the preferred width', () => {
    const shell = createResizableShell();
    try {
        shell.interaction.update(600, 260, 600, 320, null);
        shell.resize(800);
        assert.equal(shell.handle.getAttribute('aria-valuemax'), '420');
        assert.equal(shell.handle.getAttribute('aria-valuenow'), '420');
        assert.deepEqual(shell.changes, []);
        shell.resize(1200);
        assert.equal(shell.handle.getAttribute('aria-valuenow'), '600');
    } finally { shell.interaction.dispose(); }
    assert.equal(shell.observer.disconnected, true);
});

test('workspace right splitter commits captured pointer resizing and releases capture', async () => {
    const shell = createResizableShell();
    try {
        shell.pointer('pointerdown', 600);
        assert.equal(shell.handle.dataset.resizing, 'true');
        shell.pointer('pointermove', 500);
        assert.equal(shell.handle.getAttribute('aria-valuenow'), '480');
        assert.deepEqual(shell.changes, []);
        shell.pointer('pointerup', 500);
        await shell.committed;
        assert.deepEqual(shell.changes, [480]);
        assert.equal(shell.captures.size, 0);
        assert.equal(shell.handle.dataset.resizing, undefined);
    } finally { shell.interaction.dispose(); }
});

test('workspace right splitter cancels drag and ignores compact or disposed keyboard interaction', () => {
    const shell = createResizableShell();
    shell.pointer('pointerdown', 600);
    shell.pointer('pointermove', 400);
    shell.pointer('pointercancel', 400);
    assert.equal(shell.handle.dataset.resizing, undefined);
    assert.equal(shell.handle.getAttribute('aria-valuenow'), '380');
    assert.equal(shell.captures.size, 0);
    shell.body.style.display = 'block';
    shell.handle.dispatchEvent(new window.KeyboardEvent('keydown', { key: 'End', bubbles: true }));
    assert.deepEqual(shell.changes, []);
    shell.interaction.dispose();
    shell.body.style.display = 'grid';
    shell.pointer('pointerdown', 600);
    assert.equal(shell.captures.size, 0);
});

test('workspace right splitter clears drag highlighting on lost capture and disposal', () => {
    const shell = createResizableShell();
    shell.pointer('pointerdown', 600);
    shell.pointer('pointermove', 500);
    shell.pointer('lostpointercapture', 500);
    assert.equal(shell.handle.dataset.resizing, undefined);
    assert.equal(shell.handle.getAttribute('aria-valuenow'), '380');
    assert.deepEqual(shell.changes, []);
    shell.pointer('pointerdown', 600);
    assert.equal(shell.handle.dataset.resizing, 'true');
    shell.interaction.dispose();
    assert.equal(shell.handle.dataset.resizing, undefined);
    assert.equal(shell.captures.size, 0);
});

test('workspace right splitter keyboard steps increase right width toward the left', async () => {
    const shell = createResizableShell();
    try {
        const event = new window.KeyboardEvent('keydown', { key: 'ArrowLeft', shiftKey: true, bubbles: true, cancelable: true });
        shell.handle.dispatchEvent(event);
        await shell.committed;
        assert.equal(event.defaultPrevented, true);
        assert.deepEqual(shell.changes, [430]);
    } finally { shell.interaction.dispose(); }
});

test('workspace right splitter retains rapid keyboard intent across delayed and stale renders', async () => {
    const shell = createResizableShell({ deferRender: true });
    try {
        shell.handle.dispatchEvent(new window.KeyboardEvent('keydown', { key: 'ArrowLeft', shiftKey: true, bubbles: true }));
        await shell.committed;
        await new Promise(resolve => setImmediate(resolve));
        assert.equal(shell.handle.getAttribute('aria-valuenow'), '430');
        shell.interaction.update(380, 260, 600, 320, null);
        shell.body.style.removeProperty('--workspace-shell-effective-right-width');
        shell.handle.dispatchEvent(new window.KeyboardEvent('keydown', { key: 'ArrowLeft', bubbles: true }));
        await new Promise(resolve => setImmediate(resolve));
        assert.deepEqual(shell.changes, [430, 440]);
        shell.interaction.update(430, 260, 600, 320, null);
        assert.equal(shell.handle.getAttribute('aria-valuenow'), '440');
        shell.interaction.update(440, 260, 600, 320, null);
        shell.body.style.removeProperty('--workspace-shell-effective-right-width');
        shell.handle.dispatchEvent(new window.KeyboardEvent('keydown', { key: 'ArrowLeft', bubbles: true }));
        await new Promise(resolve => setImmediate(resolve));
        assert.deepEqual(shell.changes, [430, 440, 450]);
        shell.interaction.update(450, 260, 600, 320, null);
        shell.interaction.update(400, 260, 600, 320, null);
        assert.equal(shell.handle.getAttribute('aria-valuenow'), '400');
    } finally { shell.interaction.dispose(); }
});

test("error recovery bootstrap leaves ordinary pages unchanged", async () => {
    await initializeErrorRecovery(document, window);

    assert.equal(document.documentElement.className, "");
    assert.equal(document.body.childElementCount, 0);
});

test("error recovery handles controls inserted after initial page load", async () => {
    let backCalls = 0;
    await initializeErrorRecovery(document, {
        Element,
        history: { back: () => backCalls++ }
    });

    document.body.innerHTML = `
        <section class="application-error-state">
            <button type="button" data-error-action="back">Go back</button>
        </section>`;
    document.querySelector("button").click();

    assert.equal(backCalls, 1);
});

test("error recovery handles nested button content without a Blazor circuit", async () => {
    let backCalls = 0;
    let reloadCalls = 0;
    document.body.innerHTML = `
        <div class="application-error-state">
            <button type="button" data-error-action="back"><span>Go back</span></button>
            <button type="button" data-error-action="reload"><span>Reload</span></button>
            <button type="button" data-error-action="unknown">Unrelated</button>
        </div>
        <button data-error-action="reload">Outside the error state</button>`;

    await initializeErrorRecovery(document, {
        Element,
        history: { back: () => backCalls++ },
        location: { reload: () => reloadCalls++ }
    }, async () => ({ loadTheme: () => null }));

    document.querySelector('[data-error-action="back"] span').click();
    document.querySelector('[data-error-action="reload"] span').click();
    document.querySelector('[data-error-action="unknown"]').click();
    document.body.lastElementChild.click();
    document.dispatchEvent(new dom.window.Event("click"));

    assert.equal(backCalls, 1);
    assert.equal(reloadCalls, 1);
});

for (const isDarkMode of [false, true]) {
    test(`static error recovery restores the Blueprint ${isDarkMode ? "dark" : "light"} preference`, async () => {
        document.body.innerHTML = '<div class="application-error-state"></div>';
        const applied = [];

        await initializeErrorRecovery(document, window, async () => ({
            loadTheme: () => ({ isDarkMode }),
            applyDarkMode: value => applied.push(value)
        }));

        assert.deepEqual(applied, [isDarkMode]);
    });
}

test("error recovery does not load theme tooling on ordinary pages", async () => {
    let themeLoads = 0;

    await initializeErrorRecovery(document, window, async () => themeLoads++);
    document.body.click();

    assert.equal(themeLoads, 0);
});

test("search shortcuts prefer the newest usable registration", () => {
    document.body.innerHTML = `
        <input id="primary-search" value="primary">
        <input id="disabled-search" disabled>
        <input id="secondary-search" value="secondary">
    `;
    const primaryInput = document.getElementById("primary-search");
    const secondaryInput = document.getElementById("secondary-search");
    const primaryFocus = trackInputFocus(primaryInput);
    const secondaryFocus = trackInputFocus(secondaryInput);

    registerSearch("primary-registration", "primary-search");
    registerSearch("disabled-registration", "disabled-search");
    registerSearch("missing-registration", "missing-search");

    const fallbackEvent = dispatchKey(document.body, "K", { ctrlKey: true });

    assert.equal(fallbackEvent.defaultPrevented, true);
    assert.equal(primaryFocus.count, 1);
    assert.equal(secondaryFocus.count, 0);
    assert.deepEqual(primaryFocus.options, { preventScroll: true });
    assert.equal(primaryInput.selectionStart, 0);
    assert.equal(primaryInput.selectionEnd, primaryInput.value.length);

    registerSearch("secondary-registration", "secondary-search");
    dispatchKey(document.body, "k", { metaKey: true });

    assert.equal(secondaryFocus.count, 1);

    registerSearch("primary-registration", "primary-search");
    dispatchKey(document.body, "k", { ctrlKey: true });

    assert.equal(primaryFocus.count, 2);

    const preventedEvent = createKeyEvent("k", { ctrlKey: true });
    preventedEvent.preventDefault();
    document.body.dispatchEvent(preventedEvent);

    assert.equal(primaryFocus.count, 2);
});

test("search input synchronization clears stale text and emits one input mutation", () => {
    document.body.innerHTML = "<input id='search' value='stale query'>";
    const input = document.getElementById("search");
    const inputEvents = [];
    input.addEventListener("input", event => inputEvents.push({
        bubbles: event.bubbles,
        inputType: event.inputType
    }));

    clearSearchInputValue(input);
    clearSearchInputValue(document.body);

    assert.equal(input.value, "");
    assert.deepEqual(inputEvents, [{
        bubbles: true,
        inputType: "deleteContentBackward"
    }]);
});

test("empty search Space guard prevents only an unmodified leading Space and detaches independently", () => {
    document.body.innerHTML = `
        <input id="first-search">
        <input id="second-search">
    `;
    const firstInput = document.getElementById("first-search");
    const secondInput = document.getElementById("second-search");

    registerEmptySpace("first-registration", "first-search");

    assert.equal(dispatchKey(firstInput, " ").defaultPrevented, true);
    assert.equal(dispatchKey(secondInput, " ").defaultPrevented, false);
    assert.equal(dispatchKey(firstInput, " ", { ctrlKey: true }).defaultPrevented, false);
    assert.equal(dispatchKey(firstInput, "a").defaultPrevented, false);

    firstInput.value = "multi word";
    assert.equal(dispatchKey(firstInput, " ").defaultPrevented, false);

    firstInput.value = "";
    registerEmptySpace("second-registration", "second-search");
    disposeEmptySpace("first-registration");

    assert.equal(dispatchKey(firstInput, " ").defaultPrevented, false);
    assert.equal(dispatchKey(secondInput, " ").defaultPrevented, true);
});

test("search shortcuts honor custom modifiers and detach after disposal", () => {
    document.body.innerHTML = '<input id="custom-search" value="custom">';
    const input = document.getElementById("custom-search");
    const focus = trackInputFocus(input);

    registerSearch("custom-registration", "custom-search", {
        key: "/",
        requiresControlOrMeta: false,
        requiresAlt: true,
        requiresShift: true
    });

    const wrongModifiers = dispatchKey(document.body, "/", { ctrlKey: true });
    const matchingEvent = dispatchKey(document.body, "/", { altKey: true, shiftKey: true });

    assert.equal(wrongModifiers.defaultPrevented, false);
    assert.equal(matchingEvent.defaultPrevented, true);
    assert.equal(focus.count, 1);

    disposeSearch("custom-registration");

    const detachedEvent = dispatchKey(document.body, "/", { altKey: true, shiftKey: true });

    assert.equal(detachedEvent.defaultPrevented, false);
    assert.equal(focus.count, 1);
});

test("select compatibility synchronizes active descendants and owns one observer", async () => {
    document.body.innerHTML = `
        <button id="select-trigger" aria-controls="select-listbox">Select</button>
        <button id="secondary-trigger" aria-controls="not-a-listbox">Secondary</button>
        <div id="not-a-listbox"></div>
        <div id="select-listbox" role="listbox" aria-labelledby="select-trigger">
            <div id="first-option" role="option" data-focused="true">First</div>
        </div>
        <div id="unregistered-listbox" role="listbox" aria-labelledby="unknown-trigger">
            <div id="unregistered-sync-option" role="option">Unknown</div>
        </div>
    `;
    const NativeMutationObserver = dom.window.MutationObserver;
    let disconnectCount = 0;

    globalThis.MutationObserver = class extends NativeMutationObserver {
        disconnect() {
            disconnectCount++;
            super.disconnect();
        }
    };

    registerSelect("primary-select", "select-trigger");
    registerSelect("secondary-select", "secondary-trigger");

    const listbox = document.getElementById("select-listbox");
    const option = document.getElementById("first-option");
    const unregisteredListbox = document.getElementById("unregistered-listbox");
    const unregisteredOption = document.getElementById("unregistered-sync-option");

    assert.equal(listbox.getAttribute("aria-activedescendant"), "first-option");

    unregisteredOption.setAttribute("data-focused", "true");
    await settleMutationObserver();

    assert.equal(unregisteredListbox.hasAttribute("aria-activedescendant"), false);

    disposeSelect("secondary-select");

    assert.equal(disconnectCount, 0);

    option.setAttribute("data-focused", "false");
    await settleMutationObserver();

    assert.equal(listbox.hasAttribute("aria-activedescendant"), false);

    option.setAttribute("data-focused", "true");
    await settleMutationObserver();

    assert.equal(listbox.getAttribute("aria-activedescendant"), "first-option");

    disposeSelect("primary-select");

    assert.equal(disconnectCount, 1);

    const detachedEvent = dispatchKey(document.getElementById("select-trigger"), "Enter");
    assert.equal(detachedEvent.defaultPrevented, false);
});

test("select compatibility preserves trigger and listbox tab order", () => {
    document.body.innerHTML = `
        <button id="before-trigger">Before</button>
        <button id="select-trigger" aria-controls="select-listbox">Select</button>
        <button id="display-none" style="display: none">Hidden</button>
        <button id="visibility-hidden" style="visibility: hidden">Invisible</button>
        <button id="zero-size">Zero size</button>
        <div role="dialog"><button id="dialog-button">Dialog action</button></div>
        <input id="after-trigger">
        <div id="select-listbox" role="listbox" aria-labelledby="select-trigger">
            <button id="portal-button">Portal action</button>
            <div id="active-option" role="option">Active option</div>
        </div>
        <button id="last-trigger">Last</button>
        <div id="last-listbox" role="listbox" aria-labelledby="last-trigger">
            <div id="last-option" role="option">Last option</div>
        </div>
        <button id="hidden-trigger" style="display: none">Hidden trigger</button>
        <div id="missing-trigger-listbox" role="listbox" aria-labelledby="missing-trigger">
            <div id="missing-trigger-option" role="option">Missing trigger option</div>
        </div>
        <div id="unregistered-listbox" role="listbox" aria-labelledby="unknown-trigger">
            <div id="unregistered-option" role="option">Unknown option</div>
        </div>
        <div id="unlabelled-listbox" role="listbox">
            <div id="unlabelled-option" role="option">Unlabelled option</div>
        </div>
    `;

    for (const id of [
        "before-trigger",
        "select-trigger",
        "visibility-hidden",
        "dialog-button",
        "after-trigger",
        "portal-button",
        "last-trigger"
    ]) {
        markVisible(document.getElementById(id));
    }

    registerSelect("tab-select", "select-trigger");
    registerSelect("last-select", "last-trigger");
    registerSelect("hidden-select", "hidden-trigger");
    registerSelect("missing-select", "missing-trigger");

    const trigger = document.getElementById("select-trigger");
    const beforeTrigger = document.getElementById("before-trigger");
    const afterTrigger = document.getElementById("after-trigger");
    const activeOption = document.getElementById("active-option");

    assert.equal(dispatchKey(trigger, "Enter").defaultPrevented, true);
    assert.equal(dispatchKey(trigger, " ").defaultPrevented, true);

    const forwardTab = dispatchKey(trigger, "Tab");
    flushAnimationFrames();

    assert.equal(forwardTab.defaultPrevented, true);
    assert.equal(document.activeElement, afterTrigger);

    const backwardTab = dispatchKey(trigger, "Tab", { shiftKey: true });
    flushAnimationFrames();

    assert.equal(backwardTab.defaultPrevented, true);
    assert.equal(document.activeElement, beforeTrigger);

    const listboxTab = dispatchKey(activeOption, "Tab");
    flushAnimationFrames();

    assert.equal(listboxTab.defaultPrevented, true);
    assert.equal(document.activeElement, afterTrigger);
    assert.equal(dispatchKey(activeOption, "Escape").defaultPrevented, false);
    assert.equal(dispatchKey(document.getElementById("unregistered-option"), "Tab").defaultPrevented, false);
    assert.equal(dispatchKey(document.getElementById("unlabelled-option"), "Tab").defaultPrevented, false);
    assert.equal(dispatchKey(document.getElementById("last-option"), "Tab").defaultPrevented, false);
    assert.equal(dispatchKey(document.getElementById("missing-trigger-option"), "Tab").defaultPrevented, false);
    assert.equal(dispatchKey(document.getElementById("last-trigger"), "Tab").defaultPrevented, false);
    assert.equal(dispatchKey(document.getElementById("hidden-trigger"), "Tab").defaultPrevented, false);
    assert.equal(dispatchKey(document.getElementById("before-trigger"), "Enter").defaultPrevented, false);
    assert.equal(dispatchKey(document, "Enter").defaultPrevented, false);
});

test("editor workspace pointer capture returns the measured adjacent pair and releases ownership", () => {
    document.body.innerHTML = `
        <section id="left-group"></section>
        <div id="splitter"
             data-left-group-element-id="left-group"
             data-right-group-element-id="right-group"></div>
        <section id="right-group"></section>
    `;
    const leftGroup = document.getElementById("left-group");
    const rightGroup = document.getElementById("right-group");
    const splitter = document.getElementById("splitter");
    const capturedPointerIds = [];
    const releasedPointerIds = [];

    leftGroup.getBoundingClientRect = () => ({ width: 300 });
    rightGroup.getBoundingClientRect = () => ({ width: 320 });
    splitter.setPointerCapture = pointerId => capturedPointerIds.push(pointerId);
    splitter.hasPointerCapture = pointerId => capturedPointerIds.includes(pointerId);
    splitter.releasePointerCapture = pointerId => releasedPointerIds.push(pointerId);

    const measurement = capturePointer("splitter", 17);
    releasePointer("splitter", 17);

    assert.deepEqual(measurement, [300, 320, 620]);
    assert.deepEqual(capturedPointerIds, [17]);
    assert.deepEqual(releasedPointerIds, [17]);
});

test("editor workspace pointer helpers ignore unavailable or unusable elements", () => {
    document.body.innerHTML = `
        <section id="left-group"></section>
        <div id="splitter"
             data-left-group-element-id="left-group"
             data-right-group-element-id="right-group"></div>
        <section id="right-group"></section>
    `;
    const leftGroup = document.getElementById("left-group");
    const rightGroup = document.getElementById("right-group");
    const splitter = document.getElementById("splitter");
    let captureCount = 0;
    let releaseCount = 0;

    leftGroup.getBoundingClientRect = () => ({ width: 0 });
    rightGroup.getBoundingClientRect = () => ({ width: 0 });
    splitter.setPointerCapture = () => captureCount++;
    splitter.hasPointerCapture = () => false;
    splitter.releasePointerCapture = () => releaseCount++;

    assert.equal(capturePointer("missing-splitter", 1), null);
    assert.equal(capturePointer("splitter", 1), null);
    releasePointer("missing-splitter", 1);
    releasePointer("splitter", 1);
    assert.equal(captureCount, 0);
    assert.equal(releaseCount, 0);
});

test("editor workspace pointer capture tolerates a pointer released during the server round trip", () => {
    document.body.innerHTML = `
        <section id="left-group"></section>
        <div id="splitter"
             data-left-group-element-id="left-group"
             data-right-group-element-id="right-group"></div>
        <section id="right-group"></section>
    `;
    const leftGroup = document.getElementById("left-group");
    const rightGroup = document.getElementById("right-group");
    const splitter = document.getElementById("splitter");

    leftGroup.getBoundingClientRect = () => ({ width: 300 });
    rightGroup.getBoundingClientRect = () => ({ width: 320 });
    splitter.setPointerCapture = () => {
        throw new DOMException("The pointer is no longer active.", "NotFoundError");
    };

    assert.equal(capturePointer("splitter", 17), null);
});

test("editor workspace focus targets only the requested live element", () => {
    document.body.innerHTML = '<button id="workspace-tab">Tab</button>';
    const tab = document.getElementById("workspace-tab");
    const nativeFocus = tab.focus.bind(tab);
    let focusOptions;

    tab.focus = options => {
        focusOptions = options;
        nativeFocus();
    };

    assert.equal(focusElementById("missing-tab"), false);
    assert.equal(focusElementById("workspace-tab"), true);
    assert.equal(document.activeElement, tab);
    assert.deepEqual(focusOptions, { preventScroll: true });
});

test("editor workspace key guards stay root-scoped and detach cleanly", () => {
    document.body.innerHTML = `
        <section id="workspace">
            <button id="tab" role="tab">Tab</button>
            <div id="splitter" role="separator" tabindex="0"></div>
            <input id="input">
        </section>
        <button id="external-tab" role="tab">External tab</button>
    `;
    const workspace = document.getElementById("workspace");
    const tab = document.getElementById("tab");
    const splitter = document.getElementById("splitter");
    const input = document.getElementById("input");
    const externalTab = document.getElementById("external-tab");
    const nativeDocumentAddEventListener = document.addEventListener.bind(document);
    let documentListenerCount = 0;

    document.addEventListener = (...args) => {
        documentListenerCount++;
        nativeDocumentAddEventListener(...args);
    };

    registerWorkspaceGuards("workspace");

    assert.equal(dispatchKey(tab, "ArrowRight").defaultPrevented, true);
    assert.equal(dispatchKey(tab, "Home").defaultPrevented, true);
    assert.equal(dispatchKey(tab, "Delete").defaultPrevented, false);
    assert.equal(dispatchKey(splitter, "ArrowLeft").defaultPrevented, true);
    assert.equal(dispatchKey(input, "ArrowRight").defaultPrevented, false);
    assert.equal(dispatchKey(externalTab, "ArrowRight").defaultPrevented, false);
    assert.equal(documentListenerCount, 1); // The Add tab fallback follows the owned trigger into its portal.

    unregisterWorkspaceGuards("workspace");

    assert.equal(dispatchKey(tab, "ArrowRight").defaultPrevented, false);
    assert.equal(dispatchKey(splitter, "ArrowLeft").defaultPrevented, false);

    assert.equal(registerKeydownGuards("missing-workspace"), false);
});

test("Add tab opening fallback preserves End and activation, skips disabled items and detaches", () => {
    createAddTabMenu();
    registerWorkspaceGuards("workspace");
    registerWorkspaceGuards("workspace");
    const menu = document.getElementById("add-menu");
    const last = document.getElementById("browser-action");
    let selections = 0;
    last.addEventListener("click", () => selections++);
    menu.focus();
    assert.equal(dispatchKey(menu, "End").defaultPrevented, true);
    assert.equal(document.activeElement, last);
    assert.equal(dispatchKey(last, "Enter").defaultPrevented, true);
    assert.equal(selections, 1);
    assert.equal(dispatchKey(last, " ").defaultPrevented, true);
    assert.equal(selections, 2);
    unregisterWorkspaceGuards("workspace");
    menu.focus();
    assert.equal(dispatchKey(menu, "End").defaultPrevented, false);
    assert.equal(document.activeElement, menu);
    assert.equal(dispatchKey(last, "Enter").defaultPrevented, false);
    assert.equal(selections, 2);
});

test("Add tab fallback yields to Blueprint and excludes unrelated, stale and closed menus", () => {
    createAddTabMenu();
    registerWorkspaceGuards("workspace");
    const menu = document.getElementById("add-menu");
    const trigger = document.getElementById("add-trigger");
    const first = document.getElementById("empty-action");
    menu.focus();
    menu.addEventListener("keydown", event => { event.preventDefault(); first.focus(); }, { once: true });
    dispatchKey(menu, "End");
    assert.equal(document.activeElement, first);
    let selections = 0;
    first.addEventListener("click", () => selections++);
    menu.addEventListener("keydown", event => { event.preventDefault(); first.click(); }, { once: true });
    dispatchKey(first, "Enter");
    assert.equal(selections, 1);
    trigger.setAttribute("aria-controls", "different-menu");
    assert.equal(dispatchKey(menu, "End").defaultPrevented, false);
    trigger.setAttribute("aria-controls", "add-menu");
    trigger.setAttribute("aria-expanded", "false");
    assert.equal(dispatchKey(menu, "End").defaultPrevented, false);
    trigger.setAttribute("aria-expanded", "true");
    trigger.parentElement.removeAttribute("data-testid");
    assert.equal(dispatchKey(menu, "End").defaultPrevented, false);
    trigger.parentElement.setAttribute("data-testid", "editor-workspace-add-tab-host");
    assert.equal(dispatchKey(menu, "End", { ctrlKey: true }).defaultPrevented, false);
    assert.equal(dispatchKey(document.getElementById("disabled-action"), "Enter").defaultPrevented, false);
    document.body.append(trigger.parentElement);
    assert.equal(dispatchKey(menu, "End").defaultPrevented, false);
});

function createAddTabMenu() {
    document.body.innerHTML = `
        <section id="workspace"><div data-testid="editor-workspace-add-tab-host">
            <button id="add-trigger" aria-controls="add-menu" aria-expanded="true">Add tab</button>
        </div></section>
        <div id="add-menu" role="menu" aria-labelledby="add-trigger" tabindex="-1">
            <div id="empty-action" role="menuitem" tabindex="-1">Empty editor</div>
            <div id="browser-action" role="menuitem" tabindex="-1">Project Browser</div>
            <div id="disabled-action" role="menuitem" aria-disabled="true" tabindex="-1">Unavailable</div>
        </div>
    `;
}

function registerSearch(registrationId, inputId, shortcut) {
    searchRegistrationIds.add(registrationId);
    registerSearchShortcut(registrationId, inputId, shortcut);
}

function disposeSearch(registrationId) {
    disposeSearchShortcut(registrationId);
    searchRegistrationIds.delete(registrationId);
}

function registerEmptySpace(registrationId, inputId) {
    emptySpaceRegistrationIds.add(registrationId);
    registerEmptySpaceGuard(registrationId, inputId);
}

function disposeEmptySpace(registrationId) {
    disposeEmptySpaceGuard(registrationId);
    emptySpaceRegistrationIds.delete(registrationId);
}

function registerSelect(registrationId, triggerId) {
    selectRegistrationIds.add(registrationId);
    registerSelectCompatibility(registrationId, triggerId);
}

function disposeSelect(registrationId) {
    disposeSelectCompatibility(registrationId);
    selectRegistrationIds.delete(registrationId);
}

function registerWorkspaceGuards(workspaceId) {
    workspaceGuardIds.add(workspaceId);
    return registerKeydownGuards(workspaceId);
}

function unregisterWorkspaceGuards(workspaceId) {
    unregisterKeydownGuards(workspaceId);
    workspaceGuardIds.delete(workspaceId);
}

function createKeyEvent(key, options = {}) {
    return new dom.window.KeyboardEvent("keydown", {
        bubbles: true,
        cancelable: true,
        key,
        ...options
    });
}

function dispatchKey(target, key, options = {}) {
    const event = createKeyEvent(key, options);
    target.dispatchEvent(event);
    return event;
}

function trackInputFocus(input) {
    const nativeFocus = input.focus.bind(input);
    const state = { count: 0, options: undefined };

    input.focus = options => {
        state.count++;
        state.options = options;
        nativeFocus();
    };

    return state;
}

function markVisible(element) {
    element.getBoundingClientRect = () => ({
        bottom: 20,
        height: 20,
        left: 0,
        right: 100,
        top: 0,
        width: 100,
        x: 0,
        y: 0,
        toJSON: () => ({})
    });
}

function flushAnimationFrames() {
    while (animationFrameQueue.length > 0) {
        const callbacks = animationFrameQueue.splice(0);

        for (const callback of callbacks) {
            callback(0);
        }
    }
}

async function settleMutationObserver() {
    await new Promise(resolve => setTimeout(resolve, 0));
}

function createBrowserTree() {
    const root = document.createElement("div");
    root.setAttribute("role", "tree");

    function item(name, children = "") {
        return `<div role="treeitem" tabindex="-1" aria-selected="false" ${children ? 'aria-expanded="true"' : ''}>
            <div class="mb-project-browser-node__line">${children ? '<button tabindex="-1" class="mb-project-browser-node__disclosure"></button>' : ''}<button tabindex="-1" class="mb-project-browser-node__row"><span class="mb-project-browser-node__title">${name}</span></button></div>${children ? `<div role="group">${children}</div>` : ''}</div>`;
    }

    root.innerHTML = item("Model", item("Alpha") + item("Beta")) + item("Connections");
    document.body.append(root);
    registerTree(root);

    return root;
}

function treeKey(key, options = {}) {
    const event = new window.KeyboardEvent("keydown", { key, bubbles: true, cancelable: true, ...options });
    document.activeElement.dispatchEvent(event);

    return event;
}

test("Browser tree moves focus independently of activation and has one tab stop", () => {
    const root = createBrowserTree();
    const [model, alpha, beta, group] = root.querySelectorAll('[role="treeitem"]');
    let activations = 0;
    root.addEventListener("click", event => {
        if (event.target.closest('.mb-project-browser-node__row')) {
            activations++;
        }
    });
    registerTree(root);
    model.focus();
    treeKey("ArrowRight");
    assert.equal(document.activeElement, alpha);

    treeKey("ArrowDown");
    assert.equal(document.activeElement, beta);

    treeKey("ArrowUp");
    assert.equal(document.activeElement, alpha);

    treeKey("ArrowLeft");
    assert.equal(document.activeElement, model);

    treeKey("End");
    assert.equal(document.activeElement, group);

    treeKey("ArrowDown");
    assert.equal(document.activeElement, group);

    treeKey("Home");
    assert.equal(document.activeElement, model);

    treeKey("ArrowUp");
    assert.equal(document.activeElement, model);
    assert.equal(activations, 0);

    treeKey("Enter");
    treeKey(" ");
    assert.equal(activations, 2);
    assert.equal(root.querySelectorAll('[role="treeitem"][tabindex="0"]').length, 1);
    assert.equal(treeKey("Tab").defaultPrevented, false);
    assert.equal(treeKey("ArrowDown", { ctrlKey: true }).defaultPrevented, false);
    assert.equal(treeKey("ArrowDown", { isComposing: true }).defaultPrevented, false);

    disposeTree(root);
    treeKey("ArrowDown");
    assert.equal(document.activeElement, model);

    disposeTree(root);
    registerTree(null);
});

test("Browser tree expands and collapses through disclosure and recovers removed focus", async () => {
    const root = createBrowserTree();
    const [model, alpha] = root.querySelectorAll('[role="treeitem"]');
    const children = model.querySelector('[role="group"]');
    model.querySelector('.mb-project-browser-node__disclosure').addEventListener("click", () => {
        const expanded = model.getAttribute("aria-expanded") === "true";
        model.setAttribute("aria-expanded", String(!expanded));
        if (expanded) {
            children.remove();
        } else {
            model.append(children);
        }
    });
    model.focus();
    treeKey("ArrowLeft");
    assert.equal(model.getAttribute("aria-expanded"), "false");

    treeKey("ArrowRight");
    assert.equal(model.getAttribute("aria-expanded"), "true");

    treeKey("ArrowRight");
    assert.equal(document.activeElement, alpha);

    children.remove();
    await Promise.resolve();
    assert.equal(document.activeElement, model);
    assert.equal(model.tabIndex, 0);

    disposeTree(root);
});

test("Browser tree type-ahead, selection changes and independent instances preserve local focus", async () => {
    const first = createBrowserTree(), second = createBrowserTree();
    const [model, alpha, beta, group] = first.querySelectorAll('[role="treeitem"]');
    model.focus();
    treeKey("b");
    assert.equal(document.activeElement, beta);

    treeKey("b");
    assert.equal(document.activeElement, beta);

    treeKey("Home");
    treeKey("c");
    treeKey("o");
    assert.equal(document.activeElement, group);

    treeKey("Home");
    const secondModel = second.querySelector('[role="treeitem"]');
    secondModel.focus();
    alpha.setAttribute("aria-selected", "true");
    await Promise.resolve();
    assert.equal(document.activeElement, secondModel);
    assert.equal(alpha.tabIndex, 0);
    assert.equal(secondModel.tabIndex, 0);

    beta.querySelector('.mb-project-browser-node__row').click();
    assert.equal(document.activeElement, beta);

    alpha.setAttribute("aria-selected", "false");
    group.setAttribute("aria-selected", "true");
    await Promise.resolve();
    assert.equal(document.activeElement, beta);
    assert.equal(beta.tabIndex, 0);

    disposeTree(first);
    disposeTree(second);
});

test("Browser arrow disclosure waits for the Blazor expansion render", async () => {
    const root = createBrowserTree();
    const model = root.querySelector('[role="treeitem"]');
    let toggles = 0;
    model.querySelector('.mb-project-browser-node__disclosure').addEventListener("click", () => toggles++);
    model.focus();
    treeKey("ArrowLeft");
    treeKey("ArrowLeft");
    assert.equal(toggles, 1, "repeated collapse must not enqueue an expansion");

    model.setAttribute("aria-expanded", "false");
    await Promise.resolve();
    treeKey("ArrowRight");
    treeKey("ArrowRight");
    assert.equal(toggles, 2, "repeated expansion must not enqueue a collapse");

    model.setAttribute("aria-expanded", "true");
    await Promise.resolve();
    treeKey("ArrowRight");
    assert.equal(document.activeElement, model.querySelector('[role="treeitem"]'));

    disposeTree(root);
});

test("Browser row reveal scrolls only its viewport and leaves visible rows stationary", () => {
    const root = createBrowserTree();
    const viewport = document.createElement("div");
    viewport.className = "mb-project-browser__tree-viewport";
    root.replaceWith(viewport);
    viewport.append(root);
    viewport.getBoundingClientRect = () => ({ top: 100 });
    Object.defineProperty(viewport, "clientHeight", { value: 100 });
    viewport.scrollTop = 400;
    const model = root.querySelector('[role="treeitem"]');
    model.scrollIntoView = () => assert.fail("scrolling the subtree can leave its heading above the viewport");
    const row = model.querySelector('.mb-project-browser-node__row');
    row.scrollIntoView = () => assert.fail("scrollIntoView may also move workspace ancestors");
    row.getBoundingClientRect = () => ({ top: 300 - viewport.scrollTop, bottom: 332 - viewport.scrollTop });
    model.focus();
    assert.equal(viewport.scrollTop, 200, "Tab/programmatic entry reveals a row above the viewport");

    viewport.scrollTop = 0;
    treeKey("Home");
    assert.equal(viewport.scrollTop, 132, "Home reveals a row below the viewport");

    treeKey("ArrowUp");
    assert.equal(viewport.scrollTop, 132, "a boundary key must not disturb a visible row");
    assert.equal(document.activeElement, model);

    disposeTree(root);
});

test("Browser late content renders preserve the Tab return point without stealing outside focus", async () => {
    const root = createBrowserTree();
    const [model, alpha] = root.querySelectorAll('[role="treeitem"]');
    model.setAttribute("aria-selected", "true");
    await Promise.resolve();
    alpha.focus();
    const outside = document.createElement("button");
    document.body.append(outside);
    outside.focus();
    model.querySelector('.mb-project-browser-node__title').textContent = "Updated model";
    await Promise.resolve();
    assert.equal(document.activeElement, outside);
    assert.equal(alpha.tabIndex, 0);
    assert.equal(model.tabIndex, -1);
    assert.equal(root.querySelectorAll('[tabindex="0"]').length, 1);

    disposeTree(root);
});

test("Browser disclosure guards survive unrelated renders but not replaced controls or disposal", async () => {
    const root = createBrowserTree();
    const model = root.querySelector('[role="treeitem"]');
    let toggles = 0;
    root.addEventListener("click", event => {
        if (event.target.matches('.mb-project-browser-node__disclosure')) {
            toggles++;
        }
    });
    model.focus();
    treeKey("ArrowLeft");
    model.setAttribute("aria-selected", "true");
    await Promise.resolve();
    treeKey("ArrowLeft");
    assert.equal(toggles, 1, "an unrelated render does not release an in-flight toggle");

    const button = model.querySelector('.mb-project-browser-node__disclosure');
    // Filtering can remove a disclosure while its effective aria-expanded remains true.
    button.replaceWith(button.cloneNode(true));
    await Promise.resolve();
    treeKey("ArrowLeft");
    assert.equal(toggles, 2, "a newly rendered disclosure must not inherit stale pending state");

    disposeTree(root);
    registerTree(root);
    treeKey("ArrowLeft");
    assert.equal(toggles, 3, "a fresh registration has no previous in-flight request");

    disposeTree(root);
});

test("Browser focus recovery distinguishes pre-removal blur from leaving the tree", async () => {
    const root = createBrowserTree();
    const [model, alpha] = root.querySelectorAll('[role="treeitem"]');
    alpha.focus();
    // Chromium emits focusout while the removed target is still connected.
    alpha.dispatchEvent(new window.FocusEvent("focusout", { bubbles: true, relatedTarget: null }));
    alpha.remove();
    await Promise.resolve();
    assert.equal(document.activeElement, model);

    const outside = document.createElement("button");
    document.body.append(outside);
    outside.focus();
    model.setAttribute("aria-expanded", "false");
    await Promise.resolve();
    assert.equal(document.activeElement, outside, "an external focus target must not be stolen");

    disposeTree(root);
});

test("diagram mounts share a single script load", async () => {
    const { ensureDiagramScript } = await import("../../Components/UI/Organisms/Diagram/DiagramCanvas.razor.js");
    const first = ensureDiagramScript();
    const second = ensureDiagramScript();
    const scripts = document.querySelectorAll("script");
    assert.equal(scripts.length, 1);
    assert.equal(scripts[0].src, "https://bloom.test/_content/Z.Blazor.Diagrams/script.min.js");
    scripts[0].onload();
    await Promise.all([first, second]);
    assert.equal(document.querySelectorAll("script").length, 1);
});

test("a failed diagram script load can be retried", async () => {
    const { ensureDiagramScript } = await import("../../Components/UI/Organisms/Diagram/DiagramCanvas.razor.js");
    const first = ensureDiagramScript();
    const failed = assert.rejects(first, /diagram script could not be loaded/);
    document.querySelector("script").onerror();
    await failed;
    assert.equal(document.querySelectorAll("script").length, 0);
    const second = ensureDiagramScript();
    document.querySelector("script").onload();
    await second;
    assert.equal(document.querySelectorAll("script").length, 1);
});

test("an already loaded diagram script is reused", async () => {
    const { ensureDiagramScript } = await import("../../Components/UI/Organisms/Diagram/DiagramCanvas.razor.js");
    globalThis.ZBlazorDiagrams = {};
    try {
        await ensureDiagramScript();
        assert.equal(document.querySelectorAll("script").length, 0);
    } finally {
        delete globalThis.ZBlazorDiagrams;
    }
});


test("inspection scrolling is confined to its Browser and never moves focus", () => {
    const root = createBrowserTree();
    const viewport = document.createElement("div");
    viewport.className = "mb-project-browser__tree-viewport";
    document.body.append(viewport);
    viewport.append(root);
    const item = root.querySelector('[role="treeitem"]');
    item.dataset.inspected = "true";
    const row = item.querySelector(".mb-project-browser-node__row");
    Object.defineProperty(viewport, "clientHeight", { value: 100 });
    viewport.getBoundingClientRect = () => ({ top: 100, bottom: 200 });
    row.getBoundingClientRect = () => ({ top: 240, bottom: 270 });
    const focused = document.createElement("button");
    document.body.append(focused);
    focused.focus();
    scrollInspectionIntoView(root);
    assert.equal(viewport.scrollTop, 70);
    assert.equal(document.activeElement, focused);
    row.getBoundingClientRect = () => ({ top: 80, bottom: 110 });
    scrollInspectionIntoView(root);
    assert.equal(viewport.scrollTop, 50);
    row.getBoundingClientRect = () => ({ top: 130, bottom: 160 });
    scrollInspectionIntoView(root);
    assert.equal(viewport.scrollTop, 50);
    delete item.dataset.inspected;
    scrollInspectionIntoView(root);
    scrollInspectionIntoView(null);
    disposeTree(root);
    viewport.remove();
    focused.remove();
});


for (const fontOutcome of ["rejected", "settled after disposal"]) {
    test(`inspection header measures natural names and handles fonts ${fontOutcome}`, async () => {
        const original = globalThis.ResizeObserver;
        const originalFonts = Object.getOwnPropertyDescriptor(document, "fonts");
        const fontReady = Promise.withResolvers();
        Object.defineProperty(document, "fonts", { configurable: true, value: { ready: fontReady.promise } });
        let callback;
        let disconnects = 0;
        globalThis.ResizeObserver = class {
            constructor(report) { callback = report; }
            observe() {}
            disconnect() { disconnects++; }
        };
        try {
            const header = document.createElement("header");
            header.className = "mb-details-panel__header";
            header.style.cssText = "column-gap:8px;padding:0 14px";
            header.innerHTML = `<div style="margin-right:5px"></div><h2 style="position:absolute">Properties</h2>
                <nav><ol style="column-gap:2px"><li><button><span>Root</span></button></li><li><span>Current</span></li></ol></nav>
                <button class="mb-properties-copy" style="margin-left:200px"></button><button></button>`;
            document.body.append(header);
            const root = header.querySelector("nav");
            header.children[0].getBoundingClientRect = () => ({ width: 32 });
            for (const button of header.querySelectorAll(":scope > button")) button.getBoundingClientRect = () => ({ width: 14 });
            for (const item of root.querySelectorAll("li")) item.getBoundingClientRect = () => ({ width: 100 });
            let width = 100;
            const labels = root.querySelectorAll("span");
            for (const label of labels) {
                Object.defineProperty(label, "clientWidth", { get: () => 100 });
                Object.defineProperty(label, "scrollWidth", { get: () => label === labels[0] ? width : 100 });
            }
            const values = [];
            const dotnet = { invokeMethodAsync: (method, value) => { assert.equal(method, "SetRequiredWidth"); values.push(value); return Promise.resolve(); } };
            observeTrail(root, dotnet, 380, 600);
            observeTrail(root, dotnet, 380, 600);
            callback();
            width = 250;
            callback();
            callback();
            width = 500;
            observeTrail(root, dotnet, 380, 600);
            assert.deepEqual(values, [380, 469, 600]);
            if (fontOutcome === "rejected") {
                fontReady.reject(new Error("Font readiness unavailable"));
                await new Promise(resolve => setImmediate(resolve));
            }
            stopObserving(root);
            stopObserving(root);
            assert.equal(disconnects, 1);
            width = 100;
            callback();
            if (fontOutcome === "settled after disposal") {
                fontReady.resolve();
                await new Promise(resolve => setImmediate(resolve));
            }
            assert.deepEqual(values, [380, 469, 600]);
            observeTrail(null, dotnet, 380, 600);
            values.length = 0;
            observeTrail(root, dotnet, 400, 500);
            assert.deepEqual(values, [400]);
            width = 500;
            callback();
            assert.deepEqual(values, [400, 500]);
            stopObserving(root);
            header.remove();
        } finally {
            globalThis.ResizeObserver = original;
            if (originalFonts) {
                Object.defineProperty(document, "fonts", originalFonts);
            } else {
                delete document.fonts;
            }
        }
    });
}

test("diagram assets wait for one shared lazy stylesheet across simultaneous mounts", async () => {
    const { ensureDiagramAssets } = await import("../../Components/UI/Organisms/Diagram/DiagramCanvas.razor.js");
    const first = ensureDiagramAssets();
    const second = ensureDiagramAssets();
    const styles = document.querySelectorAll('link[rel="stylesheet"]');
    assert.equal(styles.length, 1);
    assert.equal(styles[0].href, "https://bloom.test/_content/Z.Blazor.Diagrams/style.min.css");
    let ready = false;
    first.then(() => { ready = true; });
    document.querySelector("script").onload();
    await Promise.resolve();
    assert.equal(ready, false);
    styles[0].onload();
    await Promise.all([first, second]);
    await ensureDiagramAssets();
    assert.equal(document.querySelectorAll('link[rel="stylesheet"]').length, 1);
    assert.equal(document.querySelectorAll("script").length, 1);
});

test("failed lazy diagram styles can retry without reloading the successful script", async () => {
    const { ensureDiagramAssets } = await import("../../Components/UI/Organisms/Diagram/DiagramCanvas.razor.js");
    const first = ensureDiagramAssets();
    const failure = assert.rejects(first, /diagram stylesheet could not be loaded/);
    document.querySelector("script").onload();
    document.querySelector('link[rel="stylesheet"]').onerror();
    await failure;
    assert.equal(document.querySelectorAll('link[rel="stylesheet"]').length, 0);
    const second = ensureDiagramAssets();
    document.querySelector('link[rel="stylesheet"]').onload();
    await second;
    assert.equal(document.querySelectorAll("script").length, 1);
});

test("diagram modules do not load native styles before a canvas requests them", async () => {
    await import("../../Components/UI/Organisms/Diagram/DiagramCanvas.razor.js");
    assert.equal(document.querySelectorAll('link[rel="stylesheet"]').length, 0);
    assert.equal(document.querySelectorAll("script").length, 0);
});

async function createDiagramCapture(parent = document.body) {
    const { attachDiagramPointerCapture } = await import("../../Components/UI/Organisms/Diagram/DiagramCanvas.razor.js");
    const canvas = document.createElement("div");
    canvas.className = "diagram-canvas";
    canvas.tabIndex = -1;
    canvas.style.cssText = 'width:600px;height:400px';
    canvas.innerHTML = "<button>Node</button>";
    const section = document.createElement('section');
    section.className = 'general-diagram';
    section.append(canvas);
    parent.append(section);
    const child = canvas.querySelector("button");
    const captures = new Map();
    for (const target of [canvas, child]) {
        target.setPointerCapture = id => captures.set(id, target);
        target.hasPointerCapture = id => captures.get(id) === target;
        target.releasePointerCapture = id => captures.delete(id);
    }
    const handle = attachDiagramPointerCapture(canvas);
    const pointer = (type, target = canvas, overrides = {}) => {
        const event = new window.Event(type, { bubbles: true, cancelable: true });
        for (const [key, value] of Object.entries({ pointerId: 1, button: 0, isPrimary: true, ...overrides })) {
            Object.defineProperty(event, key, { value });
        }
        target.dispatchEvent(event);
        return event;
    };
    return { section, canvas, child, captures, handle, pointer };
}

test("diagram captures the native hit target and allows normal activation", async () => {
    const { child, captures, handle, pointer } = await createDiagramCapture();
    assert.equal(pointer("pointerdown", child).defaultPrevented, false);
    assert.equal(captures.get(1), child);
    child.releasePointerCapture(1);
    pointer("lostpointercapture", child);
    assert.equal(pointer("click", child).defaultPrevented, false);
    assert.equal(captures.size, 0);
    handle.dispose();
});

test("focus measurement reports actual fractional geometry without moving the viewport or focus", async () => {
    const { canvas, child, handle } = await createDiagramCapture();
    canvas.style.cssText = 'width:680.75px;height:730px';
    canvas.getBoundingClientRect = () => ({ left: 538.25, top: 139.5, width: 680.75, height: 730 });
    child.getBoundingClientRect = () => ({ left: 1314.125, top: 267.25, width: 240, height: 160 });
    child.focus();
    const result = handle.measureFocus();
    assert.deepEqual(result, {
        version: 1, targetLeft: 1314.125, targetTop: 267.25, targetWidth: 240, targetHeight: 160,
        canvasLeft: 538.25, canvasTop: 139.5, canvasWidth: 680.75, canvasHeight: 730,
        canvasLayoutWidth: 680.75, canvasLayoutHeight: 730
    });
    assert.equal(handle.isFocusCurrent(result.version), true);
    assert.equal(document.activeElement, child);
    assert.equal(canvas.scrollLeft, 0);
    assert.equal(canvas.style.transform, "");
    handle.dispose();
});

test("focus measurements reject changed focus, target geometry, canvas geometry and superseded queries", async () => {
    const { canvas, child, handle } = await createDiagramCapture();
    let targetLeft = 800;
    let canvasLeft = 100.25;
    child.getBoundingClientRect = () => ({ left: targetLeft, top: 100, width: 240, height: 160 });
    canvas.getBoundingClientRect = () => ({ left: canvasLeft, top: 0, width: 600, height: 400 });
    child.focus();
    const first = handle.measureFocus();
    targetLeft++;
    assert.equal(handle.isFocusCurrent(first.version), false);
    const second = handle.measureFocus();
    canvasLeft++;
    assert.equal(handle.isFocusCurrent(second.version), false);
    const third = handle.measureFocus();
    const fourth = handle.measureFocus();
    assert.equal(handle.isFocusCurrent(third.version), false);
    assert.equal(handle.isFocusCurrent(fourth.version), true);
    canvas.focus();
    assert.equal(handle.isFocusCurrent(fourth.version), false);
    assert.equal(handle.measureFocus(), null);
    handle.dispose();
});

test("focus measurements respect nested and independent canvas ownership and removed targets", async () => {
    const outer = await createDiagramCapture();
    const nested = await createDiagramCapture(outer.canvas);
    const independent = await createDiagramCapture();
    nested.child.focus();
    assert.equal(outer.handle.measureFocus(), null);
    assert.equal(independent.handle.measureFocus(), null);
    const measurement = nested.handle.measureFocus();
    assert.equal(nested.handle.isFocusCurrent(measurement.version), true);
    nested.child.remove();
    assert.equal(nested.handle.isFocusCurrent(measurement.version), false);
    for (const fixture of [outer, nested, independent]) {
        fixture.handle.dispose();
    }
});

test("disposed focus measurement releases its target and cannot operate again", async () => {
    const { child, handle } = await createDiagramCapture();
    child.focus();
    const measurement = handle.measureFocus();
    handle.dispose();
    assert.equal(handle.isFocusCurrent(measurement.version), false);
    assert.equal(handle.measureFocus(), null);
    assert.equal(document.activeElement, child);
});

test("focus measurement reports local canvas extents independently from ancestor scaling", async () => {
    const { canvas, child, handle } = await createDiagramCapture();
    canvas.style.cssText = 'width:236px;height:149px';
    canvas.getBoundingClientRect = () => ({ left: 466.4874, top: 579.5678, width: 34.0815, height: 21.5176 });
    child.focus();
    const measurement = handle.measureFocus();
    assert.equal(measurement.canvasLayoutWidth, 236);
    assert.equal(measurement.canvasLayoutHeight, 149);
    assert.equal(measurement.canvasWidth, 34.0815);
    assert.equal(handle.isFocusCurrent(measurement.version), true);
    canvas.style.width = '237px';
    assert.equal(handle.isFocusCurrent(measurement.version), false);
    handle.dispose();
});

async function createPlacementFeedback(parent = document.body) {
    if (!diagramFrames) {
        diagramFrames = new Map();
        window.requestAnimationFrame = callback => {
            const id = nextAnimationFrameId++;
            diagramFrames.set(id, callback);
            return id;
        };
        window.cancelAnimationFrame = id => diagramFrames.delete(id);
    }
    const fixture = await createDiagramCapture(parent);
    fixture.section.getBoundingClientRect = () => ({ left: 327.203125, top: 169 });
    const showPreview = () => {
        const element = document.createElement('div');
        element.className = 'diagram-drop-preview';
        element.style.cssText = 'width:120px;height:80px';
        fixture.section.append(element);
        return element;
    };
    const flush = () => {
        const pending = [...diagramFrames.values()];
        diagramFrames.clear();
        pending.forEach(callback => callback(0));
    };
    return { ...fixture, showPreview, flush };
}

test("placement outline tracks fractional browser coordinates without accepting the drop", async () => {
    const fixture = await createPlacementFeedback();
    const preview = fixture.showPreview();
    const first = fixture.pointer('dragover', fixture.child, { clientX: 450, clientY: 280 });
    const last = fixture.pointer('dragover', fixture.child, { clientX: 500.625, clientY: 300.375 });
    assert.equal(diagramFrames.size, 1);
    fixture.flush();
    assert.equal(first.defaultPrevented, false);
    assert.equal(last.defaultPrevented, false);
    assert.equal(fixture.section.style.getPropertyValue('--diagram-drop-x'), '173.421875px');
    assert.equal(fixture.section.style.getPropertyValue('--diagram-drop-y'), '131.375px');
    assert.equal(preview.hasAttribute('data-visible'), true);
    assert.equal(preview.style.width, '120px');
    fixture.section.getBoundingClientRect = () => ({ left: 287.28125, top: 139 });
    window.dispatchEvent(new window.Event('resize'));
    fixture.flush();
    assert.equal(fixture.section.style.getPropertyValue('--diagram-drop-x'), '213.34375px');
    assert.equal(fixture.section.style.getPropertyValue('--diagram-drop-y'), '161.375px');
    preview.style.width = '180px';
    assert.equal(fixture.section.style.getPropertyValue('--diagram-drop-x'), '213.34375px');
    fixture.handle.dispose();
});

test("Pan hint uses C# markup and the existing positioning lifetime without accepting native drops", async () => {
    const fixture = await createPlacementFeedback();
    const hint = document.createElement('div');
    hint.className = 'diagram-drop-hint';
    hint.textContent = 'Pan mode: switch to Move or release Space to place elements.';
    fixture.section.append(hint);
    const event = fixture.pointer('dragover', fixture.child, { clientX: 450, clientY: 280 });
    fixture.flush();
    assert.equal(event.defaultPrevented, false);
    assert.equal(hint.hasAttribute('data-visible'), true);
    assert.equal(fixture.section.style.getPropertyValue('--diagram-drop-x'), '122.796875px');
    fixture.pointer('dragleave', fixture.child);
    assert.equal(hint.hasAttribute('data-visible'), false);
    fixture.handle.dispose();
    fixture.pointer('dragover', fixture.child, { clientX: 500, clientY: 300 });
    fixture.flush();
    assert.equal(hint.hasAttribute('data-visible'), false);
});

test("placement outline waits for authoritative C# markup and follows its removal and restoration", async () => {
    const fixture = await createPlacementFeedback();
    fixture.pointer('dragover', fixture.child, { clientX: 450, clientY: 280 });
    fixture.flush();
    assert.equal(fixture.section.querySelector('.diagram-drop-preview'), null);
    const preview = fixture.showPreview();
    await Promise.resolve();
    fixture.flush();
    assert.equal(preview.hasAttribute('data-visible'), true);
    preview.remove();
    await Promise.resolve();
    const restored = fixture.showPreview();
    await Promise.resolve();
    fixture.flush();
    assert.equal(restored.hasAttribute('data-visible'), true);
    fixture.handle.dispose();
});

for (const cancellation of ['drop', 'dragend', 'Escape', 'blur', 'dragleave']) {
    test(`placement outline clears on ${cancellation} and disposal cancels queued rendering`, async () => {
        const fixture = await createPlacementFeedback();
        const preview = fixture.showPreview();
        fixture.pointer('dragover', fixture.child, { clientX: 450, clientY: 280 });
        fixture.flush();
        if (cancellation === 'Escape') {
            document.dispatchEvent(new window.KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
        } else if (cancellation === 'blur') {
            window.dispatchEvent(new window.Event('blur'));
        } else {
            fixture.pointer(cancellation, fixture.child);
        }
        assert.equal(preview.hasAttribute('data-visible'), false);
        fixture.pointer('dragover', fixture.child, { clientX: 500, clientY: 300 });
        fixture.handle.dispose();
        fixture.handle.dispose();
        fixture.flush();
        fixture.pointer('dragover', fixture.child, { clientX: 600, clientY: 400 });
        assert.equal(diagramFrames.size, 0);
        assert.equal(preview.hasAttribute('data-visible'), false);
    });
}

test("nested and independent canvases display only their own placement outline", async () => {
    const outer = await createPlacementFeedback();
    const inner = await createPlacementFeedback(outer.canvas);
    const independent = await createPlacementFeedback();
    const outerPreview = outer.showPreview();
    const innerPreview = inner.showPreview();
    const independentPreview = independent.showPreview();
    inner.pointer('dragover', inner.child, { clientX: 450, clientY: 280 });
    inner.flush();
    assert.equal(innerPreview.hasAttribute('data-visible'), true);
    assert.equal(outerPreview.hasAttribute('data-visible'), false);
    assert.equal(independentPreview.hasAttribute('data-visible'), false);
    outer.handle.dispose();
    inner.handle.dispose();
    independent.handle.dispose();
});

test("accepted placement highlights only the requested occurrence and waits for its DOM", async () => {
    const fixture = await createPlacementFeedback();
    fixture.canvas.innerHTML = '<div class="diagram-occurrence" data-occurrence-id="retained"></div>';
    const retained = fixture.canvas.firstElementChild;
    fixture.handle.highlightPlacement('placed');
    const placed = document.createElement('div');
    placed.dataset.occurrenceId = 'placed';
    fixture.canvas.append(placed);
    await Promise.resolve();
    assert.equal(placed.classList.contains('diagram-occurrence--placed'), true);
    assert.equal(retained.classList.contains('diagram-occurrence--placed'), false);
    placed.dispatchEvent(new window.Event('animationend', { bubbles: true }));
    assert.equal(placed.classList.contains('diagram-occurrence--placed'), false);
    fixture.handle.highlightPlacement('placed');
    placed.dispatchEvent(new window.Event('animationcancel', { bubbles: true }));
    assert.equal(placed.classList.contains('diagram-occurrence--placed'), false);
    fixture.handle.highlightPlacement('placed');
    placed.remove();
    await Promise.resolve();
    assert.equal(placed.classList.contains('diagram-occurrence--placed'), false);
    fixture.canvas.append(placed);
    fixture.handle.highlightPlacement('placed');
    fixture.handle.dispose();
    fixture.handle.highlightPlacement('placed');
    assert.equal(placed.classList.contains('diagram-occurrence--placed'), false);
});

test("placement highlight rejects an occurrence owned by a nested diagram", async () => {
    const fixture = await createPlacementFeedback();
    fixture.handle.highlightPlacement('placed');
    fixture.canvas.innerHTML = '<div class="diagram-canvas"><div data-occurrence-id="placed"></div></div>';
    await Promise.resolve();
    const placed = fixture.canvas.querySelector('[data-occurrence-id="placed"]');
    assert.equal(placed.classList.contains('diagram-occurrence--placed'), false);
    fixture.handle.dispose();
});

test("reduced motion retains placement feedback without decorative arrival animation", async () => {
    const fixture = await createPlacementFeedback();
    window.matchMedia = () => ({ matches: true });
    fixture.canvas.innerHTML = '<div data-occurrence-id="placed"></div>';
    const placed = fixture.canvas.firstElementChild;
    fixture.handle.highlightPlacement('placed');
    const preview = fixture.showPreview();
    fixture.pointer('dragover', placed, { clientX: 450, clientY: 280 });
    fixture.flush();
    assert.equal(placed.classList.contains('diagram-occurrence--placed'), false);
    assert.equal(preview.hasAttribute('data-visible'), true);
    fixture.handle.dispose();
});

test("diagram capture prevents middle-button autoscroll and ignores unsupported presses", async () => {
    const { canvas, child, captures, handle, pointer } = await createDiagramCapture();
    assert.equal(pointer("pointerdown", child, { button: 1 }).defaultPrevented, true);
    assert.equal(document.activeElement, canvas);
    assert.equal(handle.hasFocus(), true);
    assert.equal(captures.get(1), child);
    handle.release();
    handle.release();
    assert.equal(pointer("pointerdown", child, { button: 2 }).defaultPrevented, false);
    pointer("pointerdown", child, { isPrimary: false });
    assert.equal(captures.size, 0);
    handle.dispose();
});

test("diagram capture follows browser focus and releases native resources on blur and disposal", async () => {
    const { canvas, child, captures, handle, pointer } = await createDiagramCapture();
    canvas.focus();
    child.focus();
    assert.equal(handle.hasFocus(), true);
    pointer("pointerdown", child);
    assert.equal(captures.get(1), child);
    window.dispatchEvent(new window.Event("blur"));
    assert.equal(handle.hasFocus(), false);
    assert.equal(captures.size, 0);
    pointer("pointerdown", child);
    handle.dispose();
    handle.dispose();
    pointer("pointerdown", child);
    assert.equal(captures.size, 0);
});

test("nested native capture is attached only to the originating canvas", async () => {
    const outer = await createDiagramCapture();
    const inner = await createDiagramCapture(outer.canvas);
    inner.pointer("pointerdown", inner.child);
    assert.equal(outer.captures.size, 0);
    assert.equal(inner.captures.get(1), inner.child);
    outer.handle.dispose();
    assert.equal(inner.captures.get(1), inner.child);
    inner.handle.dispose();
    assert.equal(inner.captures.size, 0);
});

test("resize handles prevent only directional arrow defaults while preserving Blazor event delivery", async () => {
    const { canvas, child, handle } = await createDiagramCapture();
    child.dataset.diagramResize = "node";
    const delivered = [];
    canvas.addEventListener("keydown", event => delivered.push(event.key));

    for (const key of ["ArrowLeft", "ArrowRight", "ArrowUp", "ArrowDown"]) {
        for (const shiftKey of [false, true]) {
            const event = new window.KeyboardEvent("keydown", { key, shiftKey, bubbles: true, cancelable: true });
            child.dispatchEvent(event);
            assert.equal(event.defaultPrevented, true);
            assert.equal(delivered.at(-1), key);
        }
    }

    handle.dispose();
    const afterDisposal = new window.KeyboardEvent("keydown", { key: "ArrowRight", bubbles: true, cancelable: true });
    child.dispatchEvent(afterDisposal);
    assert.equal(afterDisposal.defaultPrevented, false);
});

test("resize filtering preserves native focus navigation, Space and modified shortcuts", async () => {
    const { child, handle } = await createDiagramCapture();
    const ordinaryArrow = new window.KeyboardEvent("keydown", { key: "ArrowRight", bubbles: true, cancelable: true });
    child.dispatchEvent(ordinaryArrow);
    assert.equal(ordinaryArrow.defaultPrevented, false);
    child.dataset.diagramResize = "node";

    for (const input of [
        { key: "Tab" }, { key: "Tab", shiftKey: true }, { key: " ", code: "Space" },
        { key: "Enter" }, { key: "Escape" }, { key: "ArrowLeft", ctrlKey: true },
        { key: "ArrowRight", altKey: true }, { key: "ArrowUp", metaKey: true }
    ]) {
        const event = new window.KeyboardEvent("keydown", { ...input, bubbles: true, cancelable: true });
        child.dispatchEvent(event);
        assert.equal(event.defaultPrevented, false, JSON.stringify(input));
    }

    handle.dispose();
});

test("resize arrow filtering remains scoped to its originating canvas", async () => {
    const outer = await createDiagramCapture();
    const inner = await createDiagramCapture(outer.canvas);
    inner.child.dataset.diagramResize = "nested-node";
    inner.handle.dispose();
    const unowned = new window.KeyboardEvent("keydown", { key: "ArrowDown", bubbles: true, cancelable: true });
    inner.child.dispatchEvent(unowned);
    assert.equal(unowned.defaultPrevented, false);
    outer.child.dataset.diagramResize = "outer-node";
    const owned = new window.KeyboardEvent("keydown", { key: "ArrowDown", bubbles: true, cancelable: true });
    outer.child.dispatchEvent(owned);
    assert.equal(owned.defaultPrevented, true);
    outer.handle.dispose();
});

/**
 * Shows an app with the MCP Apps library of Bloom; the test plays the app and the McpAppFrame component.
 */
async function showTestApp({ invokeMethodAsync = async () => {} } = {}) {
    // The library writes each message it exchanges with the app.
    mock.method(console, "debug", () => {});
    globalThis.DOMParser = window.DOMParser;
    globalThis.DotNet = { createJSStreamReference: bytes => new TextDecoder().decode(bytes) };

    // As in Bloom: the page of the app, with its frame and its bar, then its card, in the side panel of the workspace, after
    // an earlier question of the conversation.
    document.body.innerHTML = `<div class="mb-workspace-shell__body">
        <aside class="mb-workspace-shell__left-panel"><button class="test-navigation">Project</button></aside>
        <div class="mb-workspace-shell__main"></div>
        <aside class="mb-workspace-shell__right-panel">
            <button class="test-question">Check the mass budget</button>
            <div class="mb-mcp-app-frame"><iframe></iframe><button class="mb-mcp-app-frame__back">Back</button></div>
            <button class="mb-mcp-app-frame__card">Trade-off</button>
        </aside>
    </div>`;
    const page = document.querySelector(".mb-mcp-app-frame");
    const frame = page.querySelector("iframe");
    const app = frame.contentWindow;
    const received = [];
    app.postMessage = message => received.push(message);

    const html = "<!doctype html><html><head><title>Batch review</title><script>start();</script></head><body></body></html>";
    const loadLibrary = () => import("../../wwwroot/lib/ext-apps/app-bridge.min.js");
    const view = await showApp(page, frame, html, { batch: 1 }, { content: [{ type: "text", text: "3 changes" }] }, { invokeMethodAsync }, loadLibrary);
    const settle = () => new Promise(resolve => setImmediate(resolve));

    const harness = {
        page,
        frame,
        view,
        async send(message) {
            window.dispatchEvent(new window.MessageEvent("message", { data: { jsonrpc: "2.0", ...message }, source: app }));
            await settle();
        },
        settle,
        answer: id => received.find(message => message.id === id),
        notification: method => received.findLast(message => message.method === method)?.params
    };

    await harness.send({ id: 1, method: "ui/initialize", params: { protocolVersion: "2026-01-26", appInfo: { name: "review", version: "1" }, appCapabilities: {} } });
    await harness.send({ method: "ui/notifications/initialized", params: {} });

    return harness;
}

test("an app gets the input and the result of its tool, in a page cut off from the network", async () => {
    document.documentElement.classList.add("dark");

    const app = await showTestApp();
    const page = new DOMParser().parseFromString(app.frame.srcdoc, "text/html");
    const policy = page.head.firstElementChild;

    assert.equal(app.answer(1).result.hostContext.theme, "dark");
    assert.deepEqual(app.notification("ui/notifications/tool-input").arguments, { batch: 1 });
    assert.equal(app.notification("ui/notifications/tool-result").content[0].text, "3 changes");
    assert.equal(app.frame.title, "Batch review");
    assert.equal(policy.httpEquiv, "Content-Security-Policy");
    assert.match(policy.content, /default-src 'none'/);

    await app.view.dispose();
});

test("an app calls a tool and tells the language model something through its component", async () => {
    const calls = [];
    const app = await showTestApp({
        async invokeMethodAsync(...call) {
            calls.push(call);
            return call[0] === "CallToolAsync" ? { content: [{ type: "text", text: "Applied." }] } : undefined;
        }
    });

    await app.send({ id: 2, method: "tools/call", params: { name: "decide_batch", arguments: { apply: true } } });
    await app.send({ id: 3, method: "tools/call", params: { name: "validate_model" } });
    await app.send({ id: 4, method: "ui/update-model-context", params: { content: [{ type: "text", text: "The batch is applied." }] } });

    assert.equal(app.answer(2).result.content[0].text, "Applied.");
    assert.deepEqual(app.answer(4).result, {});
    assert.deepEqual(calls, [
        ["CallToolAsync", "decide_batch", '{"apply":true}'],
        ["CallToolAsync", "validate_model", "{}"],
        ["UpdateContextAsync", "The batch is applied."]
    ]);

    await app.view.dispose();
});

test("an app sends a message to Hypha through its component, which can refuse it", async () => {
    const calls = [];
    const isSent = [true, false];
    const app = await showTestApp({ async invokeMethodAsync(...call) { calls.push(call); return isSent.shift(); } });

    await app.send({ id: 2, method: "ui/message", params: { role: "user", content: [{ type: "text", text: "Fix the mass of the camera." }] } });
    await app.send({ id: 3, method: "ui/message", params: { role: "user", content: [{ type: "text", text: " " }] } });

    assert.ok(app.answer(1).result.hostCapabilities.message.text);
    assert.deepEqual(app.answer(2).result, {});
    assert.equal(app.answer(3).result.isError, true);
    assert.deepEqual(calls, [["SendMessageAsync", "Fix the mass of the camera."], ["SendMessageAsync", " "]]);

    await app.view.dispose();
});

test("an app follows its content height and the theme until it is disposed", async () => {
    const app = await showTestApp();

    await app.send({ method: "ui/notifications/size-changed", params: { width: 300, height: 420 } });
    await app.send({ method: "ui/notifications/size-changed", params: { width: 0, height: 0 } });
    document.documentElement.classList.add("dark");
    await app.settle();

    assert.equal(app.frame.style.height, "420px");
    assert.equal(app.notification("ui/notifications/host-context-changed").theme, "dark");

    await app.view.dispose();
    document.documentElement.classList.remove("dark");
    await app.settle();

    assert.equal(app.notification("ui/notifications/host-context-changed").theme, "dark");
});

/**
 * Plays the top layer of the browser, which jsdom does not have, and the regions of the workspace that an opened app covers.
 * @returns {{isOpen: Function, resize: Function, observers: Array}} What tells whether a page is open, and changes the workspace.
 */
function playTopLayer() {
    const openPages = new Set();
    const observers = [];
    let contentArea = { left: 56, width: 800 };
    const areas = new Map([["mb-workspace-shell__body", () => ({ top: 48, left: 0, right: 1200, height: 800 })], ["mb-workspace-shell__main", () => contentArea]]);

    window.HTMLElement.prototype.showPopover = function () { openPages.add(this); };
    window.HTMLElement.prototype.hidePopover = function () { openPages.delete(this); };
    window.HTMLElement.prototype.getBoundingClientRect = function () {
        return areas.get(this.className)?.() ?? { top: 0, left: 0, right: 0, width: 0, height: 0 };
    };
    globalThis.ResizeObserver = class {
        constructor(callback) { this.callback = callback; this.regions = []; observers.push(this); }
        observe(region) { this.regions.push(region); }
        disconnect() { this.regions = []; }
    };

    return {
        isOpen: page => openPages.has(page),
        observers,
        resize(area) {
            contentArea = area;
            observers.filter(observer => observer.regions.some(region => region.className === "mb-workspace-shell__main")).forEach(observer => observer.callback());
        }
    };
}

test("an app that asks for the full screen is folded, and covers the workspace content once the user opens it", async () => {
    const calls = [];
    const browser = playTopLayer();
    const app = await showTestApp({ async invokeMethodAsync(...call) { calls.push(call); } });

    await app.send({ id: 2, method: "ui/request-display-mode", params: { mode: "fullscreen" } });

    assert.deepEqual(app.answer(1).result.hostContext.availableDisplayModes, ["inline", "fullscreen"]);
    assert.deepEqual(calls, [["FoldAsync", "Batch review"]]);
    assert.equal(app.answer(2), undefined, "The app must wait for the user.");

    app.view.open();
    await app.settle();

    assert.equal(browser.isOpen(app.page), true);
    assert.deepEqual([app.page.style.top, app.page.style.left, app.page.style.width, app.page.style.height], ["48px", "56px", "1144px", "800px"]);
    assert.equal(document.activeElement, app.page.querySelector(".mb-mcp-app-frame__back"));
    assert.deepEqual(app.answer(2).result, { mode: "fullscreen" });
    assert.equal(app.notification("ui/notifications/host-context-changed").displayMode, "fullscreen");

    // The navigation unfolds: the page follows the content. In a narrow workspace, it covers the side panel shown alone.
    browser.resize({ left: 320, width: 536 });
    assert.deepEqual([app.page.style.left, app.page.style.width], ["320px", "880px"]);
    browser.resize({ left: 0, width: 0 });
    assert.deepEqual([app.page.style.left, app.page.style.width], ["0px", "1200px"]);

    await app.view.dispose();
    assert.deepEqual(browser.observers.map(observer => observer.regions), [[]]);
});

test("an opened app goes back to the conversation by its Back button or by Escape, and opens again as it was", async () => {
    const browser = playTopLayer();
    const app = await showTestApp();
    await app.send({ id: 2, method: "ui/request-display-mode", params: { mode: "fullscreen" } });
    app.view.open();
    await app.settle();

    await app.send({ id: 3, method: "ui/request-display-mode", params: { mode: "inline" } });

    assert.deepEqual(app.answer(3).result, { mode: "inline" });
    assert.equal(browser.isOpen(app.page), false);
    assert.equal(document.activeElement, document.querySelector(".mb-mcp-app-frame__card"), "The focus goes back to the card.");
    assert.equal(app.notification("ui/notifications/host-context-changed").displayMode, "inline");

    app.view.open();
    app.view.open();
    document.documentElement.classList.add("dark");
    await app.settle();

    assert.equal(browser.isOpen(app.page), true);
    assert.equal(browser.observers.length, 2, "A page opened twice follows the workspace once.");
    assert.deepEqual(app.notification("ui/notifications/host-context-changed"), { theme: "dark" }, "The theme must not change the display.");

    document.dispatchEvent(new window.KeyboardEvent("keydown", { key: "Enter" }));
    assert.equal(browser.isOpen(app.page), true);
    document.dispatchEvent(new window.KeyboardEvent("keydown", { key: "Escape" }));
    await app.settle();

    assert.equal(browser.isOpen(app.page), false);
    assert.equal(app.notification("ui/notifications/host-context-changed").displayMode, "inline");

    // Closed already: the Back button of the bar changes nothing.
    app.view.close();
    assert.equal(browser.isOpen(app.page), false);

    await app.view.dispose();
    document.documentElement.classList.remove("dark");
});

test("an opened app keeps the focus off what it covers: Tab and Shift+Tab go round its bar and its frame", async () => {
    playTopLayer();
    const app = await showTestApp();
    const [back, card, question, navigation] = [".mb-mcp-app-frame__back", ".mb-mcp-app-frame__card", ".test-question", ".test-navigation"]
        .map(selector => document.querySelector(selector));
    await app.send({ id: 2, method: "ui/request-display-mode", params: { mode: "fullscreen" } });
    app.view.open();
    await app.settle();

    // Tab from the bar: the browser moves the focus on to the card, under the page.
    card.focus();
    assert.equal(document.activeElement, app.frame, "Tab from the bar goes on to the app.");

    // Shift+Tab from the start of the app: the browser moves the focus back to the question, under the page.
    question.focus();
    assert.equal(document.activeElement, back, "Shift+Tab from the app goes back to the bar.");

    // The page does not cover the navigation of the workspace.
    navigation.focus();
    assert.equal(document.activeElement, navigation);

    // Folded back into its card, the app leaves the focus alone.
    app.view.close();
    question.focus();
    assert.equal(document.activeElement, question);

    await app.view.dispose();
});

test("an app stays in the conversation when the browser has no top layer", async () => {
    const calls = [];
    const app = await showTestApp({ async invokeMethodAsync(...call) { calls.push(call); } });

    await app.send({ id: 2, method: "ui/request-display-mode", params: { mode: "fullscreen" } });
    app.view.open();

    assert.deepEqual(app.answer(1).result.hostContext.availableDisplayModes, ["inline"]);
    assert.deepEqual(app.answer(2).result, { mode: "inline" });
    assert.deepEqual(calls, []);

    await app.view.dispose();
});

const hyphaQuestion = "mb-hypha-panel__question";
const hyphaAnswer = "mb-hypha-panel__answer";

/**
 * Renders the transcript of the Hypha panel with the layout that jsdom lacks: a view 300 px high with a 12 px padding, and
 * rows stacked 10 px apart in the order of the conversation.
 * @returns {object} The transcript, and what changes it as Blazor and the browser would.
 */
function createHyphaTranscript() {
    document.body.innerHTML = `<div class="mb-hypha-panel__transcript" aria-busy="false" style="padding-top: 12px">
        <div class="mb-hypha-panel__rows"></div></div>`;
    globalThis.AbortController = window.AbortController;
    const sizes = [];
    globalThis.ResizeObserver = class {
        constructor(callback) { this.callback = callback; sizes.push(this); }
        observe() {}
        disconnect() { this.disconnected = true; }
    };

    const transcript = document.body.firstElementChild;
    const rows = transcript.firstElementChild;
    const heights = new WeakMap();
    let viewHeight = 300;
    let scrollTop = 0;
    const rowTop = row => [...rows.children].slice(0, [...rows.children].indexOf(row)).reduce((top, child) => top + heights.get(child) + 10, 12);
    const contentHeight = () => [...rows.children].reduce((height, child) => height + heights.get(child) + 10, 14);
    const maximum = () => Math.max(0, contentHeight() - viewHeight);

    Object.defineProperty(transcript, "clientHeight", { get: () => viewHeight });
    Object.defineProperty(transcript, "scrollHeight", { get: () => Math.max(viewHeight, contentHeight()) });
    Object.defineProperty(transcript, "scrollTop", { get: () => scrollTop, set: value => { scrollTop = Math.max(0, Math.min(value, maximum())); } });
    transcript.getBoundingClientRect = () => ({ top: 0, bottom: viewHeight });
    window.HTMLElement.prototype.getBoundingClientRect = function () {
        const top = rowTop(this) - scrollTop;
        return { top, bottom: top + heights.get(this) };
    };

    const resize = () => sizes.filter(observer => !observer.disconnected).forEach(observer => observer.callback([]));
    const render = async () => {
        await new Promise(resolve => setTimeout(resolve));
        resize();
    };
    const create = (className, height) => {
        const row = document.createElement(className.endsWith("__dots") ? "div" : "p");
        row.className = className;
        heights.set(row, height);
        return row;
    };

    return {
        transcript,
        maximum,
        /** @returns {number} The scroll that puts the top of the row at the top of the view. */
        top: row => rowTop(row) - 12,
        /** @returns {number} The scroll that puts the bottom of the row at the top of the view. */
        bottom: row => rowTop(row) + heights.get(row) - 12,
        /** @returns {Promise<HTMLElement>} A row added by Blazor, once laid out. */
        async add(className, height) {
            const row = create(className, height);
            rows.append(row);
            await render();
            return row;
        },
        /** @returns {Promise<HTMLElement>} The question of the user, rendered with the dots while Hypha thinks. */
        async send(height) {
            const row = create(hyphaQuestion, height);
            rows.append(row, create("mb-hypha-panel__dots", 20));
            transcript.setAttribute("aria-busy", "true");
            await render();
            return row;
        },
        /** An app asks Hypha: the dots come, and no question. */
        async ask() {
            rows.append(create("mb-hypha-panel__dots", 20));
            transcript.setAttribute("aria-busy", "true");
            await render();
        },
        /** @returns {Promise<HTMLElement>} The first text of the answer, which takes the place of the dots. */
        async answer(height) {
            rows.querySelector(".mb-hypha-panel__dots").remove();
            return this.add(hyphaAnswer, height);
        },
        async finish() {
            transcript.setAttribute("aria-busy", "false");
            await render();
        },
        grow(row, height) {
            heights.set(row, height);
            resize();
        },
        show(height) {
            viewHeight = height;
            resize();
        },
        /** The user scrolls the transcript by hand. */
        scroll(gesture, to) {
            transcript.dispatchEvent(new window.Event(gesture));
            transcript.scrollTop = to;
        }
    };
}

test("the transcript follows an answer until its question reaches the top, then stays at the start of the answer", async () => {
    const view = createHyphaTranscript();
    await view.add(hyphaQuestion, 40);
    await view.add(hyphaAnswer, 400);
    const follow = followAnswers(view.transcript);
    view.scroll("wheel", view.maximum());

    const question = await view.send(40);
    assert.equal(view.transcript.scrollTop, view.maximum(), "The question just sent shows, with the dots.");

    const answer = await view.answer(100);
    assert.equal(view.transcript.scrollTop, view.maximum(), "A short answer shows whole.");

    view.grow(answer, 1000);
    assert.equal(view.transcript.scrollTop, view.top(question), "The question reaches the top.");

    view.grow(answer, 2000);
    assert.equal(view.transcript.scrollTop, view.top(question), "The view stays at the start of the answer.");

    follow.dispose();
});

test("a user who scrolls reads where they scrolled until the next question", async () => {
    const view = createHyphaTranscript();
    await view.add(hyphaQuestion, 40);
    await view.add(hyphaAnswer, 400);
    const follow = followAnswers(view.transcript);

    await view.send(40);
    const answer = await view.answer(100);
    view.scroll("pointerdown", 0);
    view.grow(answer, 1000);
    assert.equal(view.transcript.scrollTop, 0);

    await view.finish();
    const next = await view.send(40);
    const nextAnswer = await view.answer(1000);
    assert.equal(view.transcript.scrollTop, view.top(next), "The next question is followed again.");

    view.scroll("keydown", 0);
    view.grow(nextAnswer, 2000);
    assert.equal(view.transcript.scrollTop, 0);

    follow.dispose();
});

test("the answer to an app is followed from the bottom of the app", async () => {
    const view = createHyphaTranscript();
    await view.add(hyphaQuestion, 40);
    const app = await view.add("mb-mcp-app-frame", 500);
    const follow = followAnswers(view.transcript);
    await view.finish();

    await view.ask();
    await view.answer(1000);

    assert.equal(view.transcript.scrollTop, view.bottom(app));

    follow.dispose();
});

test("the panel shown again starts at its last question, and a disposed follow changes nothing", async () => {
    const view = createHyphaTranscript();
    await view.add(hyphaQuestion, 40);
    await view.add(hyphaAnswer, 400);
    const last = await view.add(hyphaQuestion, 40);
    await view.add(hyphaAnswer, 400);
    const follow = followAnswers(view.transcript);
    assert.equal(view.transcript.scrollTop, view.top(last), "The panel opens at the last question.");

    view.scroll("touchstart", 0);
    view.show(0);
    view.show(300);
    assert.equal(view.transcript.scrollTop, view.top(last), "Shown again, the panel starts at the last question.");

    follow.dispose();
    view.transcript.scrollTop = 0;
    await view.send(40);
    view.show(0);
    view.show(300);
    assert.equal(view.transcript.scrollTop, 0);
});
