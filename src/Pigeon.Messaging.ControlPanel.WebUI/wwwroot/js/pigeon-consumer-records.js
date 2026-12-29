// Keeps consumer test history in the current tab and explicitly saved scenarios in this browser.
(() => {
    "use strict";

    const form = document.getElementById("pigeon-test-form");
    if (!form) return;

    const field = name => form.elements.namedItem(name);
    const payload = field("PayloadJson");
    const headers = field("HeadersJson");
    const metadata = field("MetadataJson");
    const publish = document.getElementById("pigeon-publish");
    const simulate = document.getElementById("pigeon-simulate");
    const confirmSend = document.getElementById("ConfirmBrokerSend");
    const confirmationStatus = document.getElementById("pigeon-send-confirmation-status");
    const nameInput = document.getElementById("pigeon-scenario-name");
    const status = document.getElementById("pigeon-scenario-status");
    const scenarioList = document.getElementById("pigeon-scenarios");
    const historyList = document.getElementById("pigeon-send-history");
    const selection = ["topic", "version", "subscription", "consumerType", "method"]
        .map(name => field(name).value);
    const suffix = JSON.stringify(selection);
    const scenarioKey = "pigeon:scenarios:" + suffix;
    const historyKey = "pigeon:history:" + suffix;

    form.addEventListener("submit", event => {
        if (event.submitter === publish && !confirmSend?.checked) {
            event.preventDefault();
            confirmationStatus.textContent = "Confirm this real broker send before publishing.";
        }
    });

    function read(storage, key) {
        try {
            const value = JSON.parse(storage.getItem(key) || "[]");
            return Array.isArray(value) ? value : [];
        } catch {
            return [];
        }
    }

    function write(storage, key, values) {
        try {
            storage.setItem(key, JSON.stringify(values));
            return true;
        } catch {
            return false;
        }
    }

    function snapshot() {
        return {
            payload: payload.value,
            headers: headers.value,
            metadata: metadata.value
        };
    }

    function load(entry) {
        if (typeof entry.payload !== "string" ||
            typeof entry.headers !== "string" ||
            typeof entry.metadata !== "string") {
            status.textContent = "This saved entry cannot be loaded.";
            return false;
        }
        payload.value = entry.payload;
        headers.value = entry.headers;
        metadata.value = entry.metadata;
        return true;
    }

    function row(label, actions) {
        const item = document.createElement("li");
        const text = document.createElement("span");
        text.textContent = label;
        item.append(text);
        for (const [caption, action] of actions) {
            const button = document.createElement("button");
            button.type = "button";
            button.className = "z-button";
            button.textContent = caption;
            button.addEventListener("click", action);
            item.append(button);
        }
        return item;
    }

    function renderScenarios() {
        const scenarios = read(localStorage, scenarioKey);
        scenarioList.replaceChildren();
        if (scenarios.length === 0) {
            scenarioList.append(row("No saved scenarios.", []));
            return;
        }
        for (const scenario of scenarios) {
            if (typeof scenario.name !== "string") continue;
            scenarioList.append(row(scenario.name, [
                ["Load", () => {
                    if (load(scenario)) status.textContent = "Scenario loaded. Choose an action to run it.";
                }],
                ["Remove", () => {
                    const remaining = read(localStorage, scenarioKey)
                        .filter(value => value.name !== scenario.name);
                    status.textContent = write(localStorage, scenarioKey, remaining)
                        ? "Scenario removed."
                        : "The browser could not update saved scenarios.";
                    renderScenarios();
                }]
            ]));
        }
    }

    function renderHistory() {
        const history = read(sessionStorage, historyKey);
        historyList.replaceChildren();
        if (history.length === 0) {
            historyList.append(row("No sends or simulations in this tab.", []));
            return;
        }
        for (const entry of history) {
            if (entry.mode !== "Broker" && entry.mode !== "Simulator") continue;
            const label = [entry.mode, entry.outcome, entry.time].join(" · ");
            historyList.append(row(label, [
                ["Replay", () => {
                    if (load(entry)) form.requestSubmit(entry.mode === "Broker" ? publish : simulate);
                }]
            ]));
        }
    }

    document.getElementById("pigeon-save-scenario").addEventListener("click", () => {
        const name = nameInput.value.trim();
        if (!name) {
            status.textContent = "Enter a scenario name before saving.";
            return;
        }
        const scenarios = read(localStorage, scenarioKey);
        if (scenarios.some(value => typeof value.name === "string" &&
            value.name.toLocaleLowerCase() === name.toLocaleLowerCase())) {
            status.textContent = "A scenario with this name already exists.";
            return;
        }
        if (scenarios.length >= 20) {
            status.textContent = "Remove a saved scenario before adding another.";
            return;
        }
        status.textContent = write(localStorage, scenarioKey, [...scenarios, { name, ...snapshot() }])
            ? "Scenario saved in this browser."
            : "The browser could not save this scenario.";
        renderScenarios();
    });

    const result = document.querySelector("[data-pigeon-execution]");
    if (result && ((result.dataset.mode === "Broker" && result.dataset.outcome === "Published") ||
        (result.dataset.mode === "Simulator" && result.dataset.outcome === "Handled"))) {
        const history = read(sessionStorage, historyKey);
        write(sessionStorage, historyKey, [{
            ...snapshot(),
            mode: result.dataset.mode,
            outcome: result.dataset.outcome,
            time: new Date().toLocaleString()
        }, ...history].slice(0, 20));
    }

    renderScenarios();
    renderHistory();
})();
