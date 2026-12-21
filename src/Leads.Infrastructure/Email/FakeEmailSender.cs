using System.Text;
using Leads.Application.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Leads.Infrastructure.Email;

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    /// <summary>Where the fake sender writes one .txt per message.</summary>
    public string OutputDirectory { get; set; } = "emails";
}

/// <summary>
/// Stands in for an SMTP/e-mail provider: writes the message to a text file. The file is named
/// after the MessageId, so a redelivered message overwrites itself instead of duplicating.
/// </summary>
internal sealed partial class FakeEmailSender(IOptions<EmailOptions> options, ILogger<FakeEmailSender> logger)
    : IEmailSender
{
    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);

        if (message.MessageId.Length == 0
            || message.MessageId.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
            || message.MessageId.Contains("..", StringComparison.Ordinal))
        {
            throw new ArgumentException($"MessageId '{message.MessageId}' is not a safe file name.", nameof(message));
        }

        var directory = options.Value.OutputDirectory;
        Directory.CreateDirectory(directory);
        var path = Path.GetFullPath(Path.Combine(directory, message.MessageId + ".txt"));

        var content = new StringBuilder()
            .Append("To: ").AppendLine(message.To)
            .Append("Subject: ").AppendLine(message.Subject)
            .AppendLine()
            .AppendLine(message.Body)
            .ToString();

        await File.WriteAllTextAsync(path, content, cancellationToken);
        LogWritten(message.MessageId, message.To, path);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Fake e-mail {MessageId} to {Recipient} written to {Path}")]
    private partial void LogWritten(string messageId, string recipient, string path);
}
