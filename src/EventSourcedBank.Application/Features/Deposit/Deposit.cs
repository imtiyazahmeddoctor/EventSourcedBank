using EventSourcedBank.Domain.Accounts;
using EventSourcedBank.Domain.Common;
using FluentValidation;
using MediatR;

namespace EventSourcedBank.Application.Features.Deposit;

public record DepositCommand(Guid AccountId, decimal Amount, string Currency, string? Reference)
    : IRequest<DepositResult>;

public record DepositResult(Guid AccountId, decimal NewBalance);

public class DepositValidator : AbstractValidator<DepositCommand>
{
    public DepositValidator()
    {
        RuleFor(x => x.AccountId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
    }
}

public class DepositHandler : IRequestHandler<DepositCommand, DepositResult>
{
    private readonly IAccountRepository _repository;

    public DepositHandler(IAccountRepository repository)
    {
        _repository = repository;
    }

    public async Task<DepositResult> Handle(DepositCommand request, CancellationToken ct)
    {
        var account = await _repository.LoadAsync(request.AccountId, ct)
            ?? throw new DomainException($"Account {request.AccountId} not found.");

        account.Deposit(new Money(request.Amount, request.Currency), request.Reference);
        await _repository.SaveAsync(account, ct);

        return new DepositResult(account.Id, account.Balance.Amount);
    }
}
