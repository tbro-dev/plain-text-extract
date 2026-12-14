document.querySelectorAll("form[data-extraction-submit]").forEach((form) => {
    form.addEventListener("submit", () => {
        const progress = document.querySelector("[data-request-progress]");
        const progressFill = document.querySelector("[data-request-progress-fill]");
        const progressBar = document.querySelector("[data-request-progress-bar]");
        const progressTitle = document.querySelector("[data-request-progress-title]");
        const progressStatus = document.querySelector("[data-request-progress-status]");
        if (!progress || !progressFill || !progressBar || !progressTitle || !progressStatus) {
            return;
        }

        const targetUrl = form.elements.namedItem("TargetUrl")?.value.trim();
        const searchKeywords = form.elements.namedItem("SearchKeywords")?.value.trim();
        const estimateSeconds = targetUrl ? 5 : 30;
        const startedAt = Date.now();
        progress.hidden = false;
        progressTitle.textContent = "Working on your request";
        progressStatus.textContent = targetUrl
            ? "A URL request usually takes a few seconds. This is an estimate, not a guaranteed completion time."
            : "A keyword search may take up to 30 seconds. This is an estimate, not a guaranteed completion time.";

        const updateProgress = () => {
            const elapsedSeconds = Math.floor((Date.now() - startedAt) / 1000);
            const percentage = Math.min(90, Math.round((elapsedSeconds / estimateSeconds) * 90));
            progressFill.style.width = `${percentage}%`;
            progressBar.setAttribute("aria-valuenow", String(percentage));
            const elapsed = elapsedSeconds === 1 ? "1 second" : `${elapsedSeconds} seconds`;
            if (elapsedSeconds > estimateSeconds) {
                progressTitle.textContent = "Still working";
                progressStatus.textContent = `Elapsed: ${elapsed}. This request is taking longer than the estimate; it is still in progress.`;
            } else {
                progressTitle.textContent = `Working on your request (${percentage}%)`;
                progressStatus.textContent = `Elapsed: ${elapsed}. Approximate estimate: ${estimateSeconds} seconds.`;
            }
        };

        updateProgress();
        window.setInterval(updateProgress, 1000);
        const submitButton = form.querySelector("button[type='submit']");
        if (submitButton) {
            submitButton.disabled = true;
            submitButton.textContent = "Working...";
        }
    });
});

function logUserEvent(eventName, element) {
    const target = {
        tag: element.tagName.toLowerCase(),
        id: element.id || undefined,
        className: typeof element.className === "string" ? element.className : undefined,
        name: element.getAttribute("name") || undefined,
        type: element.getAttribute("type") || undefined,
        dataAttributes: Array.from(element.attributes)
            .filter(attribute => attribute.name.startsWith("data-"))
            .map(attribute => attribute.name)
    };

    console.log("[UserEvent]", {
        event: eventName,
        page: window.location.pathname,
        target,
        timestamp: new Date().toISOString()
    });
}

document.addEventListener("click", (event) => {
    if (!(event.target instanceof Element)) {
        return;
    }

    const control = event.target.closest("a, button, input[type='button'], input[type='submit'], [role='button']");
    if (control) {
        logUserEvent("click", control);
    }
});

document.addEventListener("submit", (event) => {
    if (event.target instanceof HTMLFormElement) {
        logUserEvent("submit", event.target);
    }
});

document.addEventListener("change", (event) => {
    if (event.target instanceof HTMLElement && event.target.matches("input, select, textarea")) {
        logUserEvent("change", event.target);
    }
});

const readerPageLength = 2400;

function splitIntoReaderPages(text) {
    const pages = [];
    let start = 0;

    while (start < text.length) {
        let end = Math.min(start + readerPageLength, text.length);
        if (end < text.length) {
            const minimumBreak = start + readerPageLength / 2;
            const paragraphBreak = text.lastIndexOf("\n\n", end - 2);
            const lineBreak = text.lastIndexOf("\n", end - 1);
            if (paragraphBreak >= minimumBreak) {
                end = paragraphBreak + 2;
            } else if (lineBreak >= minimumBreak) {
                end = lineBreak + 1;
            } else {
                const wordBreak = text.lastIndexOf(" ", end - 1);
                if (wordBreak > start) {
                    end = wordBreak + 1;
                }
            }
        }

        pages.push({ text: text.slice(start, end), start, end });
        start = end;
    }

    return pages.length > 0 ? pages : [{ text: "", start: 0, end: 0 }];
}

function escapeRegExp(text) {
    return text.replace(/[.*+?^${}()|[\]\\]/g, "\\$&");
}

const queryHistoryStorageKey = "plain-text-extractor-query-history";
const queryHistoryList = document.querySelector("[data-query-history-list]");
const queryHistoryEmpty = document.querySelector("[data-query-history-empty]");
const queryHistoryClear = document.querySelector("[data-query-history-clear]");
const queryHistoryStatus = document.querySelector("[data-query-history-status]");
const queryHistoryForm = document.querySelector("[data-query-history-form]");
let queryHistoryEntries = [];

function isValidQueryHistoryEntry(entry) {
    return entry && typeof entry.id === "string" &&
        ((typeof entry.targetUrl === "string" && entry.targetUrl.trim().length > 0) ||
            (typeof entry.searchKeywords === "string" && entry.searchKeywords.trim().length > 0)) &&
        Number.isInteger(entry.resultsCount) && entry.resultsCount >= 1 && entry.resultsCount <= 20;
}

function saveQueryHistory() {
    try {
        localStorage.setItem(queryHistoryStorageKey, JSON.stringify(queryHistoryEntries.slice(0, 10)));
        if (queryHistoryStatus) {
            queryHistoryStatus.textContent = "";
        }
        return true;
    } catch {
        if (queryHistoryStatus) {
            queryHistoryStatus.textContent = "Could not save query history in this browser.";
        }
        return false;
    }
}

function renderQueryHistory() {
    if (!queryHistoryList) {
        return;
    }

    queryHistoryList.replaceChildren();
    queryHistoryEntries.forEach((entry) => {
        const item = document.createElement("li");
        item.className = "query-history-item";

        const openButton = document.createElement("button");
        openButton.type = "button";
        openButton.className = "btn btn-link query-history-open";
        openButton.textContent = entry.targetUrl || entry.searchKeywords;
        const keywordSearchUnavailable = !entry.targetUrl && entry.searchKeywords && queryHistoryForm?.dataset.searchEnabled !== "true";
        openButton.disabled = Boolean(keywordSearchUnavailable);
        openButton.setAttribute("aria-label", keywordSearchUnavailable
            ? `Keyword search unavailable: ${openButton.textContent}`
            : `Run saved query: ${openButton.textContent}`);
        openButton.addEventListener("click", () => {
            if (!queryHistoryForm) {
                return;
            }

            queryHistoryForm.elements.namedItem("TargetUrl").value = entry.targetUrl || "";
            queryHistoryForm.elements.namedItem("SearchKeywords").value = entry.searchKeywords || "";
            queryHistoryForm.elements.namedItem("ResultsCount").value = String(entry.resultsCount);
            queryHistoryForm.requestSubmit();
        });

        const deleteButton = document.createElement("button");
        deleteButton.type = "button";
        deleteButton.className = "btn btn-sm btn-outline-danger query-history-delete";
        deleteButton.textContent = "Delete";
        deleteButton.setAttribute("aria-label", `Delete saved query: ${openButton.textContent}`);
        deleteButton.addEventListener("click", () => {
            queryHistoryEntries = queryHistoryEntries.filter(savedEntry => savedEntry.id !== entry.id);
            saveQueryHistory();
            renderQueryHistory();
            if (queryHistoryStatus) {
                queryHistoryStatus.textContent = "Saved query deleted.";
            }
        });

        item.append(openButton, deleteButton);
        queryHistoryList.append(item);
    });

    if (queryHistoryEmpty) {
        queryHistoryEmpty.hidden = queryHistoryEntries.length > 0;
    }
    if (queryHistoryClear) {
        queryHistoryClear.disabled = queryHistoryEntries.length === 0;
    }
}

try {
    const storedEntries = JSON.parse(localStorage.getItem(queryHistoryStorageKey) || "[]");
    if (Array.isArray(storedEntries)) {
        queryHistoryEntries = storedEntries.filter(isValidQueryHistoryEntry).slice(0, 10);
    }
} catch {
    if (queryHistoryStatus) {
        queryHistoryStatus.textContent = "Could not load query history from this browser.";
    }
}
renderQueryHistory();

queryHistoryClear?.addEventListener("click", () => {
    queryHistoryEntries = [];
    saveQueryHistory();
    renderQueryHistory();
    if (queryHistoryStatus) {
        queryHistoryStatus.textContent = "All saved queries deleted.";
    }
});

window.addEventListener("storage", (event) => {
    if (event.key !== queryHistoryStorageKey) {
        return;
    }

    try {
        const storedEntries = JSON.parse(event.newValue || "[]");
        queryHistoryEntries = Array.isArray(storedEntries)
            ? storedEntries.filter(isValidQueryHistoryEntry).slice(0, 10)
            : [];
        renderQueryHistory();
    } catch {
        if (queryHistoryStatus) {
            queryHistoryStatus.textContent = "Could not load query history from this browser.";
        }
    }
});

document.querySelectorAll("[data-query-history-entry]").forEach((result) => {
    const targetUrl = result.dataset.targetUrl || "";
    const searchKeywords = result.dataset.searchKeywords || "";
    if (!targetUrl && !searchKeywords) {
        return;
    }

    const resultsCount = Number.parseInt(result.dataset.resultsCount, 10);
    const entry = {
        id: globalThis.crypto?.randomUUID?.() ?? `${Date.now()}-${Math.random()}`,
        targetUrl,
        searchKeywords,
        resultsCount: Number.isInteger(resultsCount) && resultsCount >= 1 && resultsCount <= 20 ? resultsCount : 5
    };
    const duplicateIndex = queryHistoryEntries.findIndex(savedEntry =>
        savedEntry.targetUrl === entry.targetUrl &&
        savedEntry.searchKeywords === entry.searchKeywords &&
        savedEntry.resultsCount === entry.resultsCount);
    if (duplicateIndex >= 0) {
        queryHistoryEntries.splice(duplicateIndex, 1);
    }
    queryHistoryEntries.unshift(entry);
    queryHistoryEntries = queryHistoryEntries.slice(0, 10);
    saveQueryHistory();
    renderQueryHistory();
});

document.querySelectorAll("[data-reader]").forEach((reader) => {
    const page = reader.querySelector("[data-reader-page]");
    const previous = reader.querySelector("[data-reader-previous]");
    const next = reader.querySelector("[data-reader-next]");
    const progress = reader.querySelector("[data-reader-progress]");
    const searchForm = reader.querySelector("[data-reader-search]");
    const searchInput = reader.querySelector("[data-reader-search-input]");
    const searchStatus = reader.querySelector("[data-reader-search-status]");
    const previousMatch = reader.querySelector("[data-reader-match-previous]");
    const nextMatch = reader.querySelector("[data-reader-match-next]");
    if (!page || !previous || !next || !progress || !searchForm || !searchInput ||
        !searchStatus || !previousMatch || !nextMatch) {
        return;
    }

    const fullText = page.textContent;
    page.dataset.fullText = fullText;
    const pages = splitIntoReaderPages(fullText);
    let currentPage = 0;
    let matches = [];
    let activeMatch = -1;

    const renderPageText = () => {
        const readerPage = pages[currentPage];
        const fragment = document.createDocumentFragment();
        let textPosition = readerPage.start;

        matches.forEach((match, index) => {
            if (match.end <= readerPage.start || match.start >= readerPage.end) {
                return;
            }

            const highlightStart = Math.max(match.start, readerPage.start);
            const highlightEnd = Math.min(match.end, readerPage.end);
            fragment.append(document.createTextNode(fullText.slice(textPosition, highlightStart)));
            const highlightedText = document.createElement("mark");
            highlightedText.className = index === activeMatch ? "search-match current-search-match" : "search-match";
            highlightedText.textContent = fullText.slice(highlightStart, highlightEnd);
            fragment.append(highlightedText);
            textPosition = highlightEnd;
        });

        fragment.append(document.createTextNode(fullText.slice(textPosition, readerPage.end)));
        page.replaceChildren(fragment);
    };

    const showPage = (scrollToMatch = false) => {
        renderPageText();
        progress.textContent = `Page ${currentPage + 1} of ${pages.length}`;
        previous.disabled = currentPage === 0;
        next.disabled = currentPage === pages.length - 1;
        page.scrollTop = 0;

        if (scrollToMatch) {
            reader.querySelector(".current-search-match")?.scrollIntoView({ block: "center" });
        }
    };

    const updateMatchControls = () => {
        previousMatch.disabled = activeMatch <= 0;
        nextMatch.disabled = activeMatch < 0 || activeMatch >= matches.length - 1;
    };

    const showMatch = (matchIndex) => {
        activeMatch = matchIndex;
        currentPage = matches[matchIndex].pageIndex;
        searchStatus.textContent = `Match ${matchIndex + 1} of ${matches.length}; page ${currentPage + 1} of ${pages.length}.`;
        updateMatchControls();
        showPage(true);
    };

    searchForm.addEventListener("submit", (event) => {
        event.preventDefault();
        const query = searchInput.value.trim();
        matches = [];
        activeMatch = -1;

        if (!query) {
            searchStatus.textContent = "Enter text to search.";
            updateMatchControls();
            showPage();
            return;
        }

        const matcher = new RegExp(escapeRegExp(query), "giu");
        for (const match of fullText.matchAll(matcher)) {
            const start = match.index;
            const end = start + match[0].length;
            const pageIndex = pages.findIndex(readerPage => start >= readerPage.start && start < readerPage.end);
            if (pageIndex >= 0) {
                matches.push({ start, end, pageIndex });
            }
        }

        if (matches.length === 0) {
            searchStatus.textContent = "No matches found.";
            updateMatchControls();
            showPage();
            return;
        }

        showMatch(0);
    });

    previousMatch.addEventListener("click", () => {
        if (activeMatch > 0) {
            showMatch(activeMatch - 1);
        }
    });
    nextMatch.addEventListener("click", () => {
        if (activeMatch >= 0 && activeMatch < matches.length - 1) {
            showMatch(activeMatch + 1);
        }
    });
    previous.addEventListener("click", () => {
        if (currentPage > 0) {
            currentPage--;
            showPage();
        }
    });
    next.addEventListener("click", () => {
        if (currentPage < pages.length - 1) {
            currentPage++;
            showPage();
        }
    });

    showPage();
});

document.addEventListener("click", async (event) => {
    const button = event.target.closest("[data-copy-target]");
    if (!button) {
        return;
    }

    const content = document.getElementById(button.dataset.copyTarget);
    const status = document.getElementById(button.dataset.copyStatus);
    if (!content || !status) {
        return;
    }

    try {
        await navigator.clipboard.writeText(content.dataset.fullText ?? content.innerText);
        status.textContent = "Text copied to clipboard.";
    } catch {
        status.textContent = "Could not copy text. Check clipboard permissions and try again.";
    }
});
