using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using PlainTextExtractor.Services.Export;
using PlainTextExtractor.Services.Extraction;
using PlainTextExtractor.Services.Http;
using PlainTextExtractor.Services.Readability;
using PlainTextExtractor.Services.RateLimiting;
using PlainTextExtractor.Services.Results;
using PlainTextExtractor.Services.Sanitization;
using PlainTextExtractor.Services.Search;
using PlainTextExtractor.Services.Security;

var builder = WebApplication.CreateBuilder(args);
var outboundHttpOptions = builder.Configuration
    .GetSection(OutboundHttpOptions.SectionName)
    .Get<OutboundHttpOptions>() ?? new OutboundHttpOptions();

builder.Services.AddOptions<OutboundHttpOptions>()
    .Bind(builder.Configuration.GetSection(OutboundHttpOptions.SectionName))
    .Validate(options => options.TimeoutSeconds is > 0 and <= 120,
        "Outbound HTTP timeout must be between 1 and 120 seconds.")
    .Validate(options => options.Retry.MaxRetryAttempts is >= 0 and <= 5,
        "Outbound HTTP retry attempts must be between 0 and 5.")
    .Validate(options => options.Retry.DelayMilliseconds is >= 0 and <= 5000,
        "Outbound HTTP retry delay must be between 0 and 5000 milliseconds.")
    .ValidateOnStart();

builder.Services.AddMemoryCache();
builder.Services.AddRazorPages();
builder.Services.AddRateLimiter(options =>
{
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        RateLimitPartition.GetFixedWindowLimiter(
            RequestPartitionKey.Get(context),
            _ => new FixedWindowRateLimiterOptions
            {
                AutoReplenishment = true,
                PermitLimit = 10,
                QueueLimit = 0,
                Window = TimeSpan.FromMinutes(1)
            }));
    options.OnRejected = (context, _) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter = Math.Ceiling(retryAfter.TotalSeconds).ToString();
        }

        return ValueTask.CompletedTask;
    };
});
builder.Services.AddSingleton<IHostAddressResolver, DnsHostAddressResolver>();
builder.Services.AddSingleton<IUrlSafetyValidator, UrlSafetyValidator>();
builder.Services.AddTransient<IHtmlDownloader, HtmlDownloader>();
builder.Services.AddTransient<IReadabilityService, AngleSharpReadabilityService>();
builder.Services.AddTransient<IContentExtractionService, ContentExtractionService>();
builder.Services.AddSingleton<ITextSanitizationService, HtmlTextSanitizationService>();
builder.Services.AddSingleton<IMarkdownGenerator, MarkdownGenerator>();
builder.Services.AddSingleton<IExtractionResultStore, InMemoryExtractionResultStore>();
builder.Services.Configure<BraveSearchOptions>(builder.Configuration.GetSection("Search:Brave"));
builder.Services
    .AddHttpClient<ISearchProvider, BraveSearchProvider>((serviceProvider, client) =>
    {
        var options = serviceProvider.GetRequiredService<IOptions<OutboundHttpOptions>>().Value;
        client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
    })
    .AddStandardResilienceHandler(options => ConfigureRetry(options, outboundHttpOptions));
builder.Services
    .AddHttpClient<IHttpFetchService, HttpFetchService>((serviceProvider, client) =>
    {
        var options = serviceProvider.GetRequiredService<IOptions<OutboundHttpOptions>>().Value;
        client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
        client.DefaultRequestHeaders.UserAgent.ParseAdd("PlainTextExtractorBot/1.0");
    })
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        AutomaticDecompression = DecompressionMethods.All,
        ConnectCallback = ValidatedAddressConnector.ConnectAsync,
        UseProxy = false
    })
    .AddStandardResilienceHandler(options => ConfigureRetry(options, outboundHttpOptions));

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseStatusCodePagesWithReExecute("/StatusCode/{0}");
app.UseRateLimiter();
app.UseAuthorization();

app.MapRazorPages();

app.Run();

static void ConfigureRetry(HttpStandardResilienceOptions options, OutboundHttpOptions configuration)
{
    options.Retry.MaxRetryAttempts = configuration.Retry.MaxRetryAttempts;
    options.Retry.Delay = TimeSpan.FromMilliseconds(configuration.Retry.DelayMilliseconds);
    options.Retry.BackoffType = Polly.DelayBackoffType.Exponential;
    options.Retry.UseJitter = true;
    options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(configuration.TimeoutSeconds);
}

public partial class Program { }
