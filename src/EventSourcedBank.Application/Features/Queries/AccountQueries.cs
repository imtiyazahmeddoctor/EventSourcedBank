using EventSourcedBank.Application.Common.Abstractions;
using MediatR;

namespace EventSourcedBank.Application.Features.Queries;

/// <summary>
/// Queries go through MediatR too but use IAccountReadStore, not IAccountRepository.
/// Reads hit Postgres read models. Writes hit EventStoreDB. Classic CQRS separation.
/// </summary>
public record GetAccountSummaryQuery(Guid AccountId) : IRequest<AccountSummaryDto?>;

public class GetAccountSummaryHandler : IRequestHandler<GetAccountSummaryQuery, AccountSummaryDto?>
{
    private readonly IAccountReadStore _readStore;
    public GetAccountSummaryHandler(IAccountReadStore readStore) => _readStore = readStore;

    public Task<AccountSummaryDto?> Handle(GetAccountSummaryQuery request, CancellationToken ct)
        => _readStore.GetSummaryAsync(request.AccountId, ct);
}

public record GetTransactionsQuery(Guid AccountId) : IRequest<IReadOnlyList<TransactionDto>>;

public class GetTransactionsHandler : IRequestHandler<GetTransactionsQuery, IReadOnlyList<TransactionDto>>
{
    private readonly IAccountReadStore _readStore;
    public GetTransactionsHandler(IAccountReadStore readStore) => _readStore = readStore;

    public Task<IReadOnlyList<TransactionDto>> Handle(GetTransactionsQuery request, CancellationToken ct)
        => _readStore.GetTransactionsAsync(request.AccountId, ct);
}
