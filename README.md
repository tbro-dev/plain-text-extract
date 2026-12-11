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

The application currently provides the Razor Pages scaffold and an input form for a target URL or search keywords, with a configurable result count. Submitting validates the input; fetching pages, searching, and extracting content are planned for later stages.
