using System.Net;
using PlainTextExtractor.Services.Http;
using PlainTextExtractor.Services.Readability;
using PlainTextExtractor.Services.Results;
using PlainTextExtractor.Services.Sanitization;
using PlainTextExtractor.Services.Security;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorPages();
builder.Services.AddSingleton<IHostAddressResolver, DnsHostAddressResolver>();
builder.Services.AddSingleton<IUrlSafetyValidator, UrlSafetyValidator>();
builder.Services.AddTransient<IHtmlDownloader, HtmlDownloader>();
builder.Services.AddTransient<IReadabilityService, AngleSharpReadabilityService>();
builder.Services.AddSingleton<ITextSanitizationService, HtmlTextSanitizationService>();
builder.Services.AddSingleton<IExtractionResultStore, InMemoryExtractionResultStore>();
builder.Services
    .AddHttpClient<IHttpFetchService, HttpFetchService>(client =>
    {
        client.Timeout = TimeSpan.FromSeconds(30);
        client.DefaultRequestHeaders.UserAgent.ParseAdd("PlainTextExtractorBot/1.0");
    })
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        AutomaticDecompression = DecompressionMethods.All,
        ConnectCallback = ValidatedAddressConnector.ConnectAsync,
        UseProxy = false
    });

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthorization();

app.MapRazorPages();

app.Run();
