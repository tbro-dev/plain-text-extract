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

        pages.push(text.slice(start, end));
        start = end;
    }

    return pages.length > 0 ? pages : [""];
}

document.querySelectorAll("[data-reader]").forEach((reader) => {
    const page = reader.querySelector("[data-reader-page]");
    const previous = reader.querySelector("[data-reader-previous]");
    const next = reader.querySelector("[data-reader-next]");
    const progress = reader.querySelector("[data-reader-progress]");
    if (!page || !previous || !next || !progress) {
        return;
    }

    const fullText = page.textContent;
    page.dataset.fullText = fullText;
    const pages = splitIntoReaderPages(fullText);
    let currentPage = 0;

    const showPage = () => {
        page.textContent = pages[currentPage];
        progress.textContent = `Page ${currentPage + 1} of ${pages.length}`;
        previous.disabled = currentPage === 0;
        next.disabled = currentPage === pages.length - 1;
        page.scrollTop = 0;
    };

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
