using EventSourcedBank.Domain.Accounts;
using FluentValidation;
using MediatR;

namespace EventSourcedBank.Application.Features.OpenAccount;

public record OpenAccountCommand(string OwnerName, string Currency) : IRequest<OpenAccountResult>;

public record OpenAccountResult(Guid AccountId);

public class OpenAccountValidator : AbstractValidator<OpenAccountCommand>
{
    public OpenAccountValidator()
    {
        RuleFor(x => x.OwnerName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
    }
}

public class OpenAccountHandler : IRequestHandler<OpenAccountCommand, OpenAccountResult>
{
    private readonly IAccountRepository _repository;

    public OpenAccountHandler(IAccountRepository repository)
    {
        _repository = repository;
    }

    public async Task<OpenAccountResult> Handle(OpenAccountCommand request, CancellationToken ct)
    {
        var accountId = Guid.NewGuid();
        var account = Account.Open(accountId, request.OwnerName, request.Currency);
        await _repository.SaveAsync(account, ct);
        return new OpenAccountResult(accountId);
    }
}
