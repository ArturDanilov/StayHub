using StayHub.Business.Interfaces;
using StayHub.Business.Managers;
using StayHub.Business.Models;
using StayHub.Contracts.Assistant;
using StayHub.Domain.Models;
using Xunit;

namespace StayHub.Business.Tests.Managers;

public sealed class AssistantManagerTests
{
    // 23:30 UTC is already the next day in Berlin.
    private static readonly DateTimeOffset Now = new(2026, 7, 24, 23, 30, 0, TimeSpan.Zero);

    [Fact]
    public async Task ChatAsync_BuildsReadOnlySnapshotWithoutGuestContactDetails()
    {
        var repository = new FakeReservationRepository
        {
            Reservations = [CreateReservation()]
        };
        var client = new FakeAssistantClient { Answer = "Сегодня заезжает Toni Danilov." };
        var manager = new AssistantManager(repository, client, new FixedTimeProvider(Now));

        var result = await manager.ChatAsync(
            new AssistantChatRequest { Message = "Кто сегодня заезжает?" },
            Xunit.TestContext.Current.CancellationToken);

        Assert.Equal(client.Answer, result.Answer);

        var systemPrompt = Assert.Single(client.Messages, message => message.Role == "system").Content;
        Assert.Contains("read-only", systemPrompt);
        Assert.Contains("Toni Danilov", systemPrompt);
        Assert.Contains("StayHub Lake Resort", systemPrompt);
        Assert.DoesNotContain("toni.danilov@example.com", systemPrompt);
        Assert.DoesNotContain("+49 151 00000003", systemPrompt);
    }

    [Fact]
    public async Task ChatAsync_TellsModelTheBusinessDate()
    {
        var client = new FakeAssistantClient();
        var manager = new AssistantManager(
            new FakeReservationRepository(),
            client,
            new FixedTimeProvider(Now));

        await manager.ChatAsync(
            new AssistantChatRequest { Message = "Wer reist heute an?" },
            Xunit.TestContext.Current.CancellationToken);

        Assert.Contains("Today is Saturday, 2026-07-25.", client.Messages[0].Content);
    }

    [Fact]
    public async Task ChatAsync_ConfirmedBookingWithPastArrival_IsNotNextArrival()
    {
        var today = new DateOnly(2026, 7, 25);
        var client = new FakeAssistantClient();
        var manager = new AssistantManager(
            new FakeReservationRepository
            {
                Reservations = [CreateReservation(1, today.AddDays(-3), ReservationStatus.Confirmed)]
            },
            client,
            new FixedTimeProvider(Now));

        await manager.ChatAsync(
            new AssistantChatRequest { Message = "Wer reist als Nächstes an?" },
            Xunit.TestContext.Current.CancellationToken);

        var prompt = client.Messages[0].Content;
        Assert.Contains("Next arrivals, today or later, soonest first: none.", prompt);
        Assert.Contains("Guest1 ", prompt);
    }

    [Fact]
    public async Task ChatAsync_WithManyReservations_ListsRelevantOnesAndCountsAll()
    {
        var today = new DateOnly(2026, 7, 25);
        var past = Enumerable.Range(1, 30)
            .Select(day => CreateReservation(day, today.AddDays(-day - 10), ReservationStatus.CheckedOut));
        var upcoming = Enumerable.Range(1, 30)
            .Select(day => CreateReservation(100 + day, today.AddDays(day), ReservationStatus.Confirmed));
        var longStay = CreateReservation(200, today.AddDays(-90), ReservationStatus.CheckedIn);
        var client = new FakeAssistantClient();
        var manager = new AssistantManager(
            new FakeReservationRepository { Reservations = [.. past, .. upcoming, longStay] },
            client,
            new FixedTimeProvider(Now));

        await manager.ChatAsync(
            new AssistantChatRequest { Message = "Wie viele Reservierungen gibt es?" },
            Xunit.TestContext.Current.CancellationToken);

        var prompt = client.Messages[0].Content;
        Assert.Contains("All bookings: 61 (Confirmed 30, CheckedIn 1, CheckedOut 30, Cancelled 0).", prompt);
        Assert.Contains("Only the 10 most relevant bookings are listed.", prompt);
        Assert.Contains("Guest200 ", prompt);
        Assert.Contains("Guest101 ", prompt);
        Assert.Contains("Guest1 ", prompt);
        Assert.DoesNotContain("Guest106 ", prompt);
        Assert.DoesNotContain("Guest5 ", prompt);
    }

    [Fact]
    public async Task ChatAsync_KeepsOnlyLastEightValidHistoryMessages()
    {
        var repository = new FakeReservationRepository();
        var client = new FakeAssistantClient();
        var manager = new AssistantManager(repository, client, new FixedTimeProvider(Now));
        var history = Enumerable.Range(1, 10)
            .Select(index => new AssistantConversationMessage(
                index % 2 == 0 ? "assistant" : "user",
                $"message-{index}"))
            .ToList();

        await manager.ChatAsync(
            new AssistantChatRequest
            {
                Message = "Aktuelle Frage",
                History = history
            },
            Xunit.TestContext.Current.CancellationToken);

        Assert.Equal(10, client.Messages.Count);
        Assert.DoesNotContain(client.Messages, message => message.Content == "message-1");
        Assert.DoesNotContain(client.Messages, message => message.Content == "message-2");
        Assert.Contains(client.Messages, message => message.Content == "message-3");
        Assert.Equal("Aktuelle Frage", client.Messages[^1].Content);
        Assert.Equal("user", client.Messages[^1].Role);
    }

    private static Reservation CreateReservation(int id, DateOnly arrivalDate, ReservationStatus status)
    {
        return new Reservation
        {
            Id = id,
            Guest = new Guest { Id = id, FirstName = $"Guest{id}", LastName = "Tester" },
            Property = new Property { Id = 1, Name = "StayHub Lake Resort" },
            Source = new Source { Id = 1, Name = "Mock PMS" },
            ArrivalDate = arrivalDate,
            DepartureDate = arrivalDate.AddDays(2),
            Status = status
        };
    }

    private static Reservation CreateReservation()
    {
        var property = new Property { Id = 1, Name = "StayHub Lake Resort" };
        var guest = new Guest
        {
            Id = 1,
            FirstName = "Toni",
            LastName = "Danilov",
            Email = "toni.danilov@example.com",
            Phone = "+49 151 00000003"
        };
        var source = new Source { Id = 1, Name = "Mock PMS" };

        return new Reservation
        {
            Id = 1,
            ExternalId = "MOCK-1001",
            SourceId = source.Id,
            Source = source,
            GuestId = guest.Id,
            Guest = guest,
            PropertyId = property.Id,
            Property = property,
            ArrivalDate = new DateOnly(2026, 7, 25),
            DepartureDate = new DateOnly(2026, 7, 30),
            Status = ReservationStatus.CheckedIn
        };
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class FakeAssistantClient : IAssistantClient
    {
        public string Answer { get; set; } = "Antwort";
        public IReadOnlyList<AssistantPromptMessage> Messages { get; private set; } = [];

        public Task<string> CompleteAsync(
            IReadOnlyList<AssistantPromptMessage> messages,
            CancellationToken cancellationToken = default)
        {
            Messages = messages;
            return Task.FromResult(Answer);
        }
    }

    private sealed class FakeReservationRepository : IReservationRepository
    {
        public IReadOnlyList<Reservation> Reservations { get; init; } = [];

        public Task<PagedResult<Reservation>> GetAllAsync(
            ReservationQuery query,
            CancellationToken cancellationToken = default)
        {
            var matches = Reservations
                .Where(reservation => query.Status is null || reservation.Status == query.Status)
                .Where(reservation => query.ArrivalFrom is null || reservation.ArrivalDate >= query.ArrivalFrom)
                .Where(reservation => query.ArrivalTo is null || reservation.ArrivalDate <= query.ArrivalTo)
                .ToList();
            var sorted = query.Descending
                ? matches.OrderByDescending(reservation => reservation.ArrivalDate)
                : matches.OrderBy(reservation => reservation.ArrivalDate);

            return Task.FromResult(new PagedResult<Reservation>(
                sorted.Take(query.PageSize).ToList(),
                matches.Count));
        }

        public Task<Reservation?> GetByIdAsync(int id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<Reservation?> GetByExternalIdAsync(
            int sourceId,
            string externalId,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<bool> HasDateConflictAsync(
            int propertyId,
            DateOnly arrivalDate,
            DateOnly departureDate,
            int? excludedReservationId = null,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<bool> ExternalIdExistsAsync(
            int sourceId,
            string externalId,
            int? excludedReservationId = null,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<Reservation> AddAsync(
            Reservation reservation,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public void Delete(Reservation reservation) => throw new NotSupportedException();
    }
}
