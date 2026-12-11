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

The application currently provides the Razor Pages scaffold, an input form for a target URL or search keywords, an HTTP fetch service, a URL safety validator, an HTML downloader, an AngleSharp-based readability extractor, an HTML-to-plain-text sanitizer, models for readable documents, extraction outcomes, and search results, and a results page with TXT download. The downloader validates the URL and each redirect, then pins each request to the validated IP addresses to prevent DNS rebinding. The fetch service uses `HttpClientFactory`, a 30-second timeout, an identifiable user agent, and a 10 MB response limit. The validator permits only HTTP/HTTPS and rejects localhost and non-public IP addresses, including private and link-local ranges. The readability service selects likely article content and returns the title, content HTML, and text content. The sanitizer removes scripts, styles, hidden content, and common navigation noise; it preserves readable heading, paragraph, list, and table structure while normalizing whitespace and line endings. The results page displays extracted plain text or a clear error message, with results held in memory for up to 30 minutes. Successful results can be downloaded as UTF-8 TXT files. Submitting the form currently reports that extraction and search are not connected yet.

Run the URL safety, HTML downloader, readability, and text sanitization unit tests with:

```powershell
dotnet test .\tests\PlainTextExtractor.Tests\PlainTextExtractor.Tests.csproj
```
