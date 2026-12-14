# Plain Text Extractor

Plain Text Extractor is an ASP.NET Core 10 Razor Pages application that turns web pages into clean, readable text. Submit a page URL to extract it directly, or enter keywords to search the web and extract several results. Review the extracted content in the browser, then download each successful page as a UTF-8 text file or Markdown document.

## Get started

### Requirements

- .NET 10 SDK
- A Brave Search API key if you want to use keyword search (direct URL extraction does not require one)

### Run locally

From PowerShell in the repository folder:

```powershell
dotnet restore .\PlainTextExtractor.csproj
dotnet build .\PlainTextExtractor.csproj
dotnet run --project .\PlainTextExtractor.csproj
```

Open [http://localhost:5186](http://localhost:5186) in your browser. Stop the application with **Ctrl+C**.

### Configure keyword search

Set the Brave Search key in the same PowerShell session before running the application. Replace the placeholder with your key:

```powershell
$env:Search__Brave__ApiKey = "your-brave-search-api-key"
dotnet run --project .\PlainTextExtractor.csproj
```

The key is only needed for keyword searches. The provider validates queries and requested result counts (1–20), and returns search titles, URLs, and snippets. Do not commit API keys to source control; use environment variables or a production secret store.

## Features

### Extraction and exports

- Accepts a target URL or search keywords; search result count defaults to five. Bare domains such as `example.com` automatically use HTTPS.
- Uses Brave Search for keyword queries, then extracts result pages as a batch.
- Extracts likely article content with AngleSharp-based readability processing, including titles and meaningful body content.
- Converts content to readable plain text, preserving headings, paragraphs, lists, and tables while removing scripts, styles, hidden elements, and common navigation noise.
- Displays individual successes and failures together; one failed page does not stop the rest of a batch.
- Processes up to four pages concurrently while preserving result order.
- Offers per-page UTF-8 TXT and Markdown downloads, plus a button to copy the complete extracted text to the clipboard.
- Presents long results in a paginated, reader-style window with previous/next controls and a page indicator.
- Searches extracted text case-insensitively, highlights matches, and navigates to the reader page containing each match.
- Saves up to 10 recent URL and keyword queries in browser local storage. The sidebar can rerun individual queries, delete one entry, or clear all history; entries remain on that browser only.
- Shows an accessible progress bar and elapsed time after submission, with an approximate duration based on direct URL versus keyword search; it signals when work exceeds the estimate.
- Keeps batches in memory for up to 30 minutes.

### Security and reliability

- Allows HTTP and HTTPS only. Rejects localhost and non-public addresses, including private and link-local IP ranges.
- Validates redirects and pins each connection to the validated address to mitigate DNS rebinding and redirect-based SSRF.
- Limits downloaded page content to 10 MB and configures HTTP clients with a 30-second default timeout and the `PlainTextExtractorBot/1.0` user agent.
- Caches successful page responses for five minutes and search responses for ten minutes, with a shared 128 MB size limit. Choosing **Start another request** evicts the current batch and its associated page/search cache entries; remaining entries expire or are evicted as the size limit is reached.
- Uses Polly-based HTTP resilience with up to three retries, exponential backoff, jitter, and a 30-second total request timeout by default.
- Logs failures server-side and shows generic user-facing extraction errors. Unhandled application errors display a request-correlated error page; HTTP errors display status-specific pages.

## Configuration

HTTP resilience settings are in the `OutboundHttp` section of `appsettings.json`. They can be overridden with environment variables:

| Setting | Default | Description |
| --- | ---: | --- |
| `OutboundHttp__TimeoutSeconds` | `30` | Total outbound request timeout in seconds (valid range: 1–120). |
| `OutboundHttp__Retry__MaxRetryAttempts` | `3` | Maximum retry attempts (valid range: 0–5). |
| `OutboundHttp__Retry__DelayMilliseconds` | `200` | Base retry delay in milliseconds (valid range: 0–5000); exponential backoff and jitter are applied. |
| `Search__Brave__ApiKey` | Not set | Brave Search API key; required only for keyword searches. |

Invalid HTTP resilience settings fail validation at application startup.

## Tests

Run the complete unit and integration test suite with:

```powershell
dotnet test .\tests\PlainTextExtractor.Tests\PlainTextExtractor.Tests.csproj
```

The tests cover URL/SSRF validation, sanitization and readability, search behavior, extraction and caching, exports, rate-limit partitioning, and integration workflows for form submission, results, downloads, retry behavior, and error pages.
