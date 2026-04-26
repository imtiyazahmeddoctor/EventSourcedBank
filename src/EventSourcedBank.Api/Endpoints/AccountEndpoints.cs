using EventSourcedBank.Application.Features.Deposit;
using EventSourcedBank.Application.Features.OpenAccount;
using EventSourcedBank.Application.Features.Queries;
using EventSourcedBank.Application.Features.Transfer;
using EventSourcedBank.Application.Features.Withdraw;
using FluentValidation;
using MediatR;

namespace EventSourcedBank.Api.Endpoints;

public static class AccountEndpoints
{
    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/accounts").WithTags("Accounts");

        group.MapPost("/", async (
            OpenAccountRequest req, IMediator mediator,
            IValidator<OpenAccountCommand> validator, CancellationToken ct) =>
        {
            var cmd = new OpenAccountCommand(req.OwnerName, req.Currency);
            var validation = await validator.ValidateAsync(cmd, ct);
            if (!validation.IsValid) return Results.ValidationProblem(validation.ToDictionary());

            var result = await mediator.Send(cmd, ct);
            return Results.Created($"/accounts/{result.AccountId}", result);
        })
        .WithName("OpenAccount")
        .WithSummary("Open a new account");

        group.MapPost("/{id:guid}/deposit", async (
            Guid id, AmountRequest req, IMediator mediator,
            IValidator<DepositCommand> validator, CancellationToken ct) =>
        {
            var cmd = new DepositCommand(id, req.Amount, req.Currency, req.Reference);
            var validation = await validator.ValidateAsync(cmd, ct);
            if (!validation.IsValid) return Results.ValidationProblem(validation.ToDictionary());

            var result = await mediator.Send(cmd, ct);
            return Results.Ok(result);
        })
        .WithName("Deposit");

        group.MapPost("/{id:guid}/withdraw", async (
            Guid id, AmountRequest req, IMediator mediator,
            IValidator<WithdrawCommand> validator, CancellationToken ct) =>
        {
            var cmd = new WithdrawCommand(id, req.Amount, req.Currency, req.Reference);
            var validation = await validator.ValidateAsync(cmd, ct);
            if (!validation.IsValid) return Results.ValidationProblem(validation.ToDictionary());

            var result = await mediator.Send(cmd, ct);
            return Results.Ok(result);
        })
        .WithName("Withdraw");

        group.MapPost("/{id:guid}/transfer", async (
            Guid id, TransferRequest req, IMediator mediator,
            IValidator<TransferCommand> validator, CancellationToken ct) =>
        {
            var transferId = req.TransferId ?? Guid.NewGuid();
            var cmd = new TransferCommand(id, req.DestinationAccountId, req.Amount, req.Currency, transferId);
            var validation = await validator.ValidateAsync(cmd, ct);
            if (!validation.IsValid) return Results.ValidationProblem(validation.ToDictionary());

            var result = await mediator.Send(cmd, ct);
            return Results.Ok(result);
        })
        .WithName("Transfer");

        group.MapGet("/{id:guid}", async (Guid id, IMediator mediator, CancellationToken ct) =>
        {
            var result = await mediator.Send(new GetAccountSummaryQuery(id), ct);
            return result is null ? Results.NotFound() : Results.Ok(result);
        })
        .WithName("GetAccountSummary");

        group.MapGet("/{id:guid}/transactions", async (Guid id, IMediator mediator, CancellationToken ct) =>
        {
            var result = await mediator.Send(new GetTransactionsQuery(id), ct);
            return Results.Ok(result);
        })
        .WithName("GetTransactions");

        return app;
    }

    public record OpenAccountRequest(string OwnerName, string Currency);
    public record AmountRequest(decimal Amount, string Currency, string? Reference);
    public record TransferRequest(Guid DestinationAccountId, decimal Amount, string Currency, Guid? TransferId);
}
