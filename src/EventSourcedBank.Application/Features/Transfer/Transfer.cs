using EventSourcedBank.Domain.Accounts;
using EventSourcedBank.Domain.Common;
using FluentValidation;
using MediatR;

namespace EventSourcedBank.Application.Features.Transfer;

public record TransferCommand(
    Guid SourceAccountId,
    Guid DestinationAccountId,
    decimal Amount,
    string Currency,
    Guid TransferId // supplied by caller for idempotency
) : IRequest<TransferResult>;

public record TransferResult(Guid TransferId, decimal SourceNewBalance);

public class TransferValidator : AbstractValidator<TransferCommand>
{
    public TransferValidator()
    {
        RuleFor(x => x.SourceAccountId).NotEmpty();
        RuleFor(x => x.DestinationAccountId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
        RuleFor(x => x.TransferId).NotEmpty();
        RuleFor(x => x).Must(x => x.SourceAccountId != x.DestinationAccountId)
            .WithMessage("Source and destination accounts must differ.");
    }
}

/// <summary>
/// NOTE ON DESIGN: This is a simplified transfer. A production system would
/// typically model this as a saga (process manager) with compensating actions
/// because two aggregate writes cannot be in one transaction in event-sourced
/// systems. For this portfolio project we do source-debit then destination-credit
/// sequentially and document the trade-off in ADR-0005.
/// </summary>
public class TransferHandler : IRequestHandler<TransferCommand, TransferResult>
{
    private readonly IAccountRepository _repository;

    public TransferHandler(IAccountRepository repository)
    {
        _repository = repository;
    }

    public async Task<TransferResult> Handle(TransferCommand request, CancellationToken ct)
    {
        var source = await _repository.LoadAsync(request.SourceAccountId, ct)
            ?? throw new DomainException($"Source account {request.SourceAccountId} not found.");
        var destination = await _repository.LoadAsync(request.DestinationAccountId, ct)
            ?? throw new DomainException($"Destination account {request.DestinationAccountId} not found.");

        var amount = new Money(request.Amount, request.Currency);

        source.InitiateTransfer(request.TransferId, request.DestinationAccountId, amount);
        await _repository.SaveAsync(source, ct);

        destination.ReceiveTransfer(request.TransferId, request.SourceAccountId, amount);
        await _repository.SaveAsync(destination, ct);

        return new TransferResult(request.TransferId, source.Balance.Amount);
    }
}
