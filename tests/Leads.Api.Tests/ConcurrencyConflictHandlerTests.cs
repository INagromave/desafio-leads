using System.Text.Json;
using Leads.Application.Abstractions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Leads.Api.Tests;

public sealed class ConcurrencyConflictHandlerTests(SqlServerContainer sql)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_lost_concurrency_race_becomes_a_409_problem()
    {
        await using var factory = new ApiFactory(sql.NewDatabaseConnectionString());
        await using var scope = factory.Services.CreateAsyncScope();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        context.Response.Body = new MemoryStream();

        var handled = false;
        foreach (var handler in scope.ServiceProvider.GetServices<IExceptionHandler>())
        {
            handled |= await handler.TryHandleAsync(context, new ConcurrencyConflictException("changed meanwhile"), Ct);
        }

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status409Conflict, context.Response.StatusCode);
        context.Response.Body.Position = 0;
        var problem = await JsonSerializer.DeserializeAsync<JsonElement>(context.Response.Body, cancellationToken: Ct);
        Assert.Equal("Lead.ConcurrentChange", problem.GetProperty("code").GetString());
        Assert.Equal("changed meanwhile", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Other_exceptions_are_left_to_the_default_500_handling()
    {
        await using var factory = new ApiFactory(sql.NewDatabaseConnectionString());
        await using var scope = factory.Services.CreateAsyncScope();
        var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };

        foreach (var handler in scope.ServiceProvider.GetServices<IExceptionHandler>())
        {
            Assert.False(await handler.TryHandleAsync(context, new InvalidOperationException("boom"), Ct));
        }
    }
}
