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

The application currently provides the Razor Pages scaffold, an input form for a target URL or search keywords, an HTTP fetch service, a URL safety validator, and an HTML downloader. The downloader validates the URL and each redirect, then pins each request to the validated IP addresses to prevent DNS rebinding. The fetch service uses `HttpClientFactory`, a 30-second timeout, an identifiable user agent, and a 10 MB response limit. The validator permits only HTTP/HTTPS and rejects localhost and non-public IP addresses, including private and link-local ranges. The downloader is not yet connected to form submission. Search and content extraction are planned for later stages.

Run the URL safety and HTML downloader unit tests with:

```powershell
dotnet test .\tests\PlainTextExtractor.Tests\PlainTextExtractor.Tests.csproj
```
