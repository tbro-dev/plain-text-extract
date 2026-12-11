namespace PlainTextExtractor.Services.Http;

public sealed class OutboundHttpOptions
{
    public const string SectionName = "OutboundHttp";

    public int TimeoutSeconds { get; set; } = 30;

    public RetryOptions Retry { get; set; } = new();

    public sealed class RetryOptions
    {
        public int MaxRetryAttempts { get; set; } = 3;

        public int DelayMilliseconds { get; set; } = 200;
    }
}
