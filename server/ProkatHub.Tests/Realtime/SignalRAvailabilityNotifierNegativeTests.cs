using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using ProkatHub.Api.Realtime;

namespace ProkatHub.Tests.Realtime;

/// <summary>Negative counterparts of <see cref="SignalRAvailabilityNotifierTests"/>.</summary>
public class SignalRAvailabilityNotifierNegativeTests
{
    private static readonly DateOnly From = new(2026, 12, 1);
    private static readonly DateOnly To = new(2026, 12, 3);

    private readonly IHubContext<AvailabilityHub, IAvailabilityClient> _hub =
        Substitute.For<IHubContext<AvailabilityHub, IAvailabilityClient>>();
    private readonly SignalRAvailabilityNotifier _notifier;

    public SignalRAvailabilityNotifierNegativeTests() =>
        _notifier = new SignalRAvailabilityNotifier(_hub, NullLogger<SignalRAvailabilityNotifier>.Instance);

    // Counterpart of Change_is_broadcast_to_every_connected_client.
    [Fact]
    public async Task Hub_that_cannot_reach_its_clients_does_not_fail_the_change()
    {
        _hub.Clients.Throws(new InvalidOperationException("Hub is shutting down"));

        var exception = await Record.ExceptionAsync(() => _notifier.AvailabilityChangedAsync(7, From, To));

        Assert.Null(exception);
    }

    // Counterpart of Failed_broadcast_does_not_fail_the_saved_change.
    [Fact]
    public async Task Cancelled_broadcast_does_not_fail_the_saved_change()
    {
        var everyone = Substitute.For<IAvailabilityClient>();
        _hub.Clients.All.Returns(everyone);
        everyone.AvailabilityChanged(Arg.Any<AvailabilityChanged>()).ThrowsAsync(new OperationCanceledException());

        var exception = await Record.ExceptionAsync(() => _notifier.AvailabilityChangedAsync(7, From, To));

        Assert.Null(exception);
    }
}
