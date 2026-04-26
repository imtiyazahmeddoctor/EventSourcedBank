using EventSourcedBank.Domain.Accounts;
using EventSourcedBank.Domain.Common;
using FluentValidation;
using MediatR;

namespace EventSourcedBank.Application.Features.Withdraw;

public record WithdrawCommand(Guid AccountId, decimal Amount, string Currency, string? Reference)
    : IRequest<WithdrawResult>;

public record WithdrawResult(Guid AccountId, decimal NewBalance);

public class WithdrawValidator : AbstractValidator<WithdrawCommand>
{
    public WithdrawValidator()
    {
        RuleFor(x => x.AccountId).NotEmpty();
        RuleFor(x => x.Amount).GreaterThan(0);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
    }
}

public class WithdrawHandler : IRequestHandler<WithdrawCommand, WithdrawResult>
{
    private readonly IAccountRepository _repository;

    public WithdrawHandler(IAccountRepository repository)
    {
        _repository = repository;
    }

    public async Task<WithdrawResult> Handle(WithdrawCommand request, CancellationToken ct)
    {
        var account = await _repository.LoadAsync(request.AccountId, ct)
            ?? throw new DomainException($"Account {request.AccountId} not found.");

        account.Withdraw(new Money(request.Amount, request.Currency), request.Reference);
        await _repository.SaveAsync(account, ct);

        return new WithdrawResult(account.Id, account.Balance.Amount);
    }
}
