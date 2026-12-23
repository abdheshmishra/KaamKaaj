using FluentValidation;
using WorkerMarketplace.Application.Chat.Contracts;

namespace WorkerMarketplace.Application.Chat;

/// <summary>A client id, and text up to 2000 characters and/or one photo (UX-36).</summary>
public sealed class SendChatMessageRequestValidator : AbstractValidator<SendChatMessageRequest>
{
    public const int MaxBody = 2000;

    public SendChatMessageRequestValidator()
    {
        RuleFor(x => x.ClientMessageId).NotEmpty().WithErrorCode("REQUIRED");
        RuleFor(x => x.Body).MaximumLength(MaxBody).WithErrorCode("MAX_LENGTH")
            .WithMessage($"A message can be up to {MaxBody} characters.");
        RuleFor(x => x.Body).Must((x, body) => !string.IsNullOrWhiteSpace(body) || x.UploadId is not null)
            .WithErrorCode("REQUIRED").WithMessage("Write a message or add a photo.");
    }
}

public sealed class MarkChatReadRequestValidator : AbstractValidator<MarkChatReadRequest>
{
    public MarkChatReadRequestValidator() =>
        RuleFor(x => x.LastReadMessageId).NotEmpty().WithErrorCode("REQUIRED");
}

/// <summary>A reason from the list; a note up to 500 characters (required for "other" — checked by the service).</summary>
public sealed class ReportChatMessageRequestValidator : AbstractValidator<ReportChatMessageRequest>
{
    public const int MaxNote = 500;

    public ReportChatMessageRequestValidator()
    {
        RuleFor(x => x.ReasonCode).NotEmpty().WithErrorCode("REQUIRED");
        RuleFor(x => x.Note).MaximumLength(MaxNote).WithErrorCode("MAX_LENGTH");
    }
}
