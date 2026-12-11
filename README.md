# Plain Text Extractor

An ASP.NET Core 10 Razor Pages application for extracting web content and exporting it as plain text.

## Start the application

1. Install the **.NET 10 SDK**.
2. Open PowerShell in the repository folder.
3. Restore dependencies and build the project:

   ```powershell
   dotnet restore .\PlainTextExtractor.csproj
   dotnet build .\PlainTextExtractor.csproj
   ```

4. Start the app:

   ```powershell
   dotnet run --project .\PlainTextExtractor.csproj
   ```

5. Open [http://localhost:5186](http://localhost:5186) in your browser. Press **Ctrl+C** in PowerShell to stop the app.

The application currently provides the Razor Pages scaffold, an input form for a target URL or search keywords, an HTTP fetch service, a URL safety validator, an HTML downloader, an AngleSharp-based readability extractor, an HTML-to-plain-text sanitizer, models for readable documents, individual and batch extraction outcomes, and search results, a Brave Search provider, and a results page with TXT and Markdown downloads. The downloader validates the URL and each redirect, then pins each request to the validated IP addresses to prevent DNS rebinding. The fetch service uses `HttpClientFactory`, a 30-second timeout, an identifiable user agent, a 10 MB response limit, and caches successful page responses for five minutes. Search results are cached for ten minutes. The application allows up to 10 requests per minute per authenticated user, or per remote IP address for anonymous visitors; excess requests receive HTTP 429. The validator permits only HTTP/HTTPS and rejects localhost and non-public IP addresses, including private and link-local ranges. Batch extraction processes up to four URLs concurrently, preserves input order in the results, and reports failures per page without stopping the rest of the batch. The readability service selects likely article content and returns the title, content HTML, and text content. The sanitizer removes scripts, styles, hidden content, and common navigation noise; it preserves readable heading, paragraph, list, and table structure while normalizing whitespace and line endings. Batch results are held in memory for up to 30 minutes. Successful pages can be downloaded individually as UTF-8 TXT or Markdown files. Keyword search uses the Brave Search API and requires an API key from Brave Search. Set the key in PowerShell before starting the app (replace the placeholder with your key):

```powershell
$env:Search__Brave__ApiKey = "your-brave-search-api-key"
dotnet run --project .\PlainTextExtractor.csproj
```

The provider validates the query and requested count, returns titles, URLs, and snippets, and reports missing credentials or provider failures explicitly. Keyword search feeds the batch extraction workflow.

Outbound HTTP calls use Polly-based retry and timeout resilience. Defaults are a 30-second request timeout, up to three retries with exponential backoff and jitter; configure them under `OutboundHttp` in `appsettings.json` or with environment variables such as `OutboundHttp__Retry__MaxRetryAttempts`. Values are validated at startup. Production exceptions are logged server-side while users see generic error messages; unhandled errors use the request-correlated error page, and HTTP error statuses render a matching status page.

The test project includes unit coverage for SSRF URL validation, HTML sanitization, readability extraction, search provider behavior, batch extraction, caching, result downloads, and request rate-limit partitioning, plus integration tests for form-to-results extraction and TXT/Markdown downloads. Run the full suite with:

```powershell
dotnet test .\tests\PlainTextExtractor.Tests\PlainTextExtractor.Tests.csproj
```
