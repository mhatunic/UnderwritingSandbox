using UnderwritingSandbox.Application.Messaging;
using UnderwritingSandbox.Application.Quotes.CreateQuote;

namespace UnderwritingSandbox.UnitTests;

public sealed class CreateQuotePipelineTests
{
    [Fact]
    public async Task SendAsync_NegativePremium_ReturnsValidationErrorWithoutRunningHandler()
    {
        var mediator = new Mediator<CreateQuoteCommand, CreateQuoteResult>(
            new HandlerThatMustNotRun(), [new CreateQuoteValidationBehavior()]);

        var result = await mediator.SendAsync(new(12, -100m, 1_000_000m, 10_000m, "EUROPE"), CancellationToken.None);

        var invalid = Assert.IsType<CreateQuoteResult.Invalid>(result);
        Assert.Equal(["Premium ne može biti negativan."], invalid.Errors["premium"]);
    }

    private sealed class HandlerThatMustNotRun : IRequestHandler<CreateQuoteCommand, CreateQuoteResult>
    {
        public Task<CreateQuoteResult> HandleAsync(CreateQuoteCommand request, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Validation must reject this command before the handler runs.");
    }
}
