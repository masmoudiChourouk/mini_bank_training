using MiniBank.Accounts.Data;
using MiniBank.Accounts.Domain;

namespace MiniBank.Accounts.Endpoints;

public sealed record CustomerDto(string Id, string FullName, string Segment, string City)
{
    public static CustomerDto From(Customer customer) =>
        new(customer.Id, customer.FullName, customer.Segment.ToString(), customer.City);
}

public static class CustomerEndpoints
{
    public static IEndpointRouteBuilder MapCustomerEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/customers");

        group.MapGet("/", (string? search, InMemoryAccountStore store) =>
            store.Customers
                .Where(c => string.IsNullOrWhiteSpace(search)
                            || c.FullName.Contains(search, StringComparison.OrdinalIgnoreCase)
                            || c.Id.Contains(search, StringComparison.OrdinalIgnoreCase))
                .Select(CustomerDto.From));

        group.MapGet("/{id}", (string id, InMemoryAccountStore store) =>
            store.FindCustomer(id) is { } customer
                ? Results.Ok(CustomerDto.From(customer))
                : Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Client introuvable"));

        return app;
    }
}
