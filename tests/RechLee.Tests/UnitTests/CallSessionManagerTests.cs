using RechLee.API.Services;

namespace RechLee.Tests.UnitTests;

/// <summary>
/// CallSessionManager durum geçişleri, meşgul/çevrimdışı kontrolleri, sahiplik doğrulaması ve disconnect temizliğini test eder.
/// </summary>
public sealed class CallSessionManagerTests
{
    [Fact]
    public void TryCreateCall_WhenSelfCall_ShouldReturnFalse()
    {
        // Arrange
        var manager = new CallSessionManager();
        var userId = Guid.NewGuid();
        manager.OnUserConnected(userId, "conn-1");

        // Act
        var created = manager.TryCreateCall(userId, "conn-1", userId, "video", out var callId, out var error);

        // Assert
        Assert.False(created);
        Assert.Equal(string.Empty, callId);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Theory]
    [InlineData("")]
    [InlineData("screen")]
    [InlineData("livestream")]
    public void TryCreateCall_WhenCallTypeInvalid_ShouldReturnFalse(string invalidCallType)
    {
        // Arrange
        var manager = new CallSessionManager();
        var callerId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();
        manager.OnUserConnected(callerId, "conn-caller");
        manager.OnUserConnected(recipientId, "conn-recipient");

        // Act
        var created = manager.TryCreateCall(callerId, "conn-caller", recipientId, invalidCallType, out var callId, out var error);

        // Assert
        Assert.False(created);
        Assert.Equal(string.Empty, callId);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void TryCreateCall_WhenRecipientOffline_ShouldReturnFalse()
    {
        // Arrange
        var manager = new CallSessionManager();
        var callerId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();
        manager.OnUserConnected(callerId, "conn-caller");

        // Act
        var created = manager.TryCreateCall(callerId, "conn-caller", recipientId, "audio", out _, out var error);

        // Assert
        Assert.False(created);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void TryCreateCall_WhenCallerOrRecipientBusy_ShouldReturnFalse()
    {
        // Arrange
        var manager = new CallSessionManager();
        var aliceId = Guid.NewGuid();
        var bobId = Guid.NewGuid();
        var charlieId = Guid.NewGuid();

        manager.OnUserConnected(aliceId, "conn-alice");
        manager.OnUserConnected(bobId, "conn-bob");
        manager.OnUserConnected(charlieId, "conn-charlie");

        var firstCreated = manager.TryCreateCall(aliceId, "conn-alice", bobId, "video", out _, out _);
        Assert.True(firstCreated);

        // Act: Caller Alice is busy
        var callerBusy = manager.TryCreateCall(aliceId, "conn-alice", charlieId, "audio", out _, out var callerBusyError);

        // Act: Recipient Bob is busy
        var recipientBusy = manager.TryCreateCall(charlieId, "conn-charlie", bobId, "audio", out _, out var recipientBusyError);

        // Assert
        Assert.False(callerBusy);
        Assert.False(string.IsNullOrWhiteSpace(callerBusyError));
        Assert.False(recipientBusy);
        Assert.False(string.IsNullOrWhiteSpace(recipientBusyError));
    }

    [Fact]
    public void TryAcceptAndRejectCall_ShouldAllowOnlyCalleeWhileRinging()
    {
        // Arrange
        var manager = new CallSessionManager();
        var aliceId = Guid.NewGuid();
        var bobId = Guid.NewGuid();
        var charlieId = Guid.NewGuid();

        manager.OnUserConnected(aliceId, "conn-alice");
        manager.OnUserConnected(bobId, "conn-bob");
        manager.OnUserConnected(charlieId, "conn-charlie");

        Assert.True(manager.TryCreateCall(aliceId, "conn-alice", bobId, "audio", out var callId, out _));

        // Act & Assert: Caller and third party cannot accept or reject
        Assert.False(manager.TryAcceptCall(callId, aliceId, "conn-alice", out _, out _));
        Assert.False(manager.TryAcceptCall(callId, charlieId, "conn-charlie", out _, out _));
        Assert.False(manager.TryRejectCall(callId, aliceId, out _, out _));
        Assert.False(manager.TryRejectCall(callId, charlieId, out _, out _));

        // Act: Callee accepts
        var accepted = manager.TryAcceptCall(callId, bobId, "conn-bob", out var acceptedCallerId, out _);
        Assert.True(accepted);
        Assert.Equal(aliceId, acceptedCallerId);

        // Assert: Cannot accept again or reject once Active
        Assert.False(manager.TryAcceptCall(callId, bobId, "conn-bob", out _, out _));
        Assert.False(manager.TryRejectCall(callId, bobId, out _, out _));
    }

    [Fact]
    public void TryRejectCall_WhenCalleeRejects_ShouldNotifyCallerAndFreeBothUsers()
    {
        // Arrange
        var manager = new CallSessionManager();
        var aliceId = Guid.NewGuid();
        var bobId = Guid.NewGuid();

        manager.OnUserConnected(aliceId, "conn-alice");
        manager.OnUserConnected(bobId, "conn-bob");
        Assert.True(manager.TryCreateCall(aliceId, "conn-alice", bobId, "video", out var callId, out _));

        // Act
        var rejected = manager.TryRejectCall(callId, bobId, out var callerId, out _);

        // Assert
        Assert.True(rejected);
        Assert.Equal(aliceId, callerId);
        Assert.False(manager.TryGetOtherParticipant(callId, aliceId, out _));
        Assert.True(manager.TryCreateCall(aliceId, "conn-alice", bobId, "audio", out _, out _));
    }

    [Fact]
    public void TryGetOtherParticipantAndTryEndCall_WhenNonParticipant_ShouldReturnFalse()
    {
        // Arrange
        var manager = new CallSessionManager();
        var aliceId = Guid.NewGuid();
        var bobId = Guid.NewGuid();
        var charlieId = Guid.NewGuid();

        manager.OnUserConnected(aliceId, "conn-alice");
        manager.OnUserConnected(bobId, "conn-bob");
        manager.OnUserConnected(charlieId, "conn-charlie");

        Assert.True(manager.TryCreateCall(aliceId, "conn-alice", bobId, "video", out var callId, out _));
        Assert.True(manager.TryAcceptCall(callId, bobId, "conn-bob", out _, out _));

        // Act & Assert: Non-participant denied
        Assert.False(manager.TryGetOtherParticipant(callId, charlieId, out _));
        Assert.False(manager.TryEndCall(callId, charlieId, out _, out _));

        // Act & Assert: Participants allowed
        Assert.True(manager.TryGetOtherParticipant(callId, aliceId, out var bobFromAlice));
        Assert.Equal(bobId, bobFromAlice);

        Assert.True(manager.TryGetOtherParticipant(callId, bobId, out var aliceFromBob));
        Assert.Equal(aliceId, aliceFromBob);

        Assert.True(manager.TryEndCall(callId, bobId, out var otherId, out _));
        Assert.Equal(aliceId, otherId);
        Assert.False(manager.TryGetOtherParticipant(callId, aliceId, out _));
    }

    [Fact]
    public void OnUserDisconnected_WhenSecondaryTabDisconnects_ShouldKeepCallUntilCallTabOrLastConnectionDrops()
    {
        // Arrange
        var manager = new CallSessionManager();
        var aliceId = Guid.NewGuid();
        var bobId = Guid.NewGuid();

        manager.OnUserConnected(aliceId, "alice-tab-1");
        manager.OnUserConnected(aliceId, "alice-tab-2");
        manager.OnUserConnected(bobId, "bob-tab-1");
        manager.OnUserConnected(bobId, "bob-tab-2");

        Assert.True(manager.TryCreateCall(aliceId, "alice-tab-1", bobId, "video", out var callId, out _));

        // Act 1: Alice closes non-call tab -> call stays open
        var aliceTab2Drop = manager.OnUserDisconnected(aliceId, "alice-tab-2");
        Assert.Null(aliceTab2Drop);

        // Act 2: Bob closes first tab while still Ringing (CalleeConnectionId == null) and bob-tab-2 alive -> call stays open
        var bobTab1Drop = manager.OnUserDisconnected(bobId, "bob-tab-1");
        Assert.Null(bobTab1Drop);

        // Act 3: Bob accepts on bob-tab-2
        Assert.True(manager.TryAcceptCall(callId, bobId, "bob-tab-2", out _, out _));

        // Act 4: Bob reconnects another tab and then drops bob-tab-2 (active CalleeConnectionId) -> call MUST end!
        manager.OnUserConnected(bobId, "bob-tab-3");
        var bobCallTabDrop = manager.OnUserDisconnected(bobId, "bob-tab-2");

        // Assert
        Assert.NotNull(bobCallTabDrop);
        Assert.Equal(callId, bobCallTabDrop.CallId);
        Assert.Equal(aliceId, bobCallTabDrop.OtherParticipantId);
        Assert.False(manager.TryGetOtherParticipant(callId, aliceId, out _));
    }

    [Fact]
    public void OnUserDisconnected_WhenRingingCalleeLastConnectionDrops_ShouldEndCall()
    {
        // Arrange
        var manager = new CallSessionManager();
        var aliceId = Guid.NewGuid();
        var bobId = Guid.NewGuid();

        manager.OnUserConnected(aliceId, "alice-1");
        manager.OnUserConnected(bobId, "bob-1");
        Assert.True(manager.TryCreateCall(aliceId, "alice-1", bobId, "audio", out var callId, out _));

        // Act
        var ended = manager.OnUserDisconnected(bobId, "bob-1");

        // Assert
        Assert.NotNull(ended);
        Assert.Equal(callId, ended.CallId);
        Assert.Equal(aliceId, ended.OtherParticipantId);

        // Subsequent call to Bob fails because Bob is offline
        Assert.False(manager.TryCreateCall(aliceId, "alice-1", bobId, "audio", out _, out _));
    }

    [Fact]
    public void RemoveCallIfRinging_ShouldOnlyRemoveRingingCalls()
    {
        // Arrange
        var manager = new CallSessionManager();
        var aliceId = Guid.NewGuid();
        var bobId = Guid.NewGuid();

        manager.OnUserConnected(aliceId, "alice-1");
        manager.OnUserConnected(bobId, "bob-1");
        Assert.True(manager.TryCreateCall(aliceId, "alice-1", bobId, "audio", out var ringingCallId, out _));

        // Act 1: Remove ringing call
        manager.RemoveCallIfRinging(ringingCallId);
        Assert.False(manager.TryGetOtherParticipant(ringingCallId, aliceId, out _));

        // Act 2: Active call is NOT removed by RemoveCallIfRinging
        Assert.True(manager.TryCreateCall(aliceId, "alice-1", bobId, "video", out var activeCallId, out _));
        Assert.True(manager.TryAcceptCall(activeCallId, bobId, "bob-1", out _, out _));
        manager.RemoveCallIfRinging(activeCallId);

        Assert.True(manager.TryGetOtherParticipant(activeCallId, aliceId, out _));
    }

    [Fact]
    public void TryGetOtherParticipant_WhileRinging_ShouldReturnFalseUntilAccepted()
    {
        // Arrange
        var manager = new CallSessionManager();
        var aliceId = Guid.NewGuid();
        var bobId = Guid.NewGuid();

        manager.OnUserConnected(aliceId, "alice-1");
        manager.OnUserConnected(bobId, "bob-1");
        Assert.True(manager.TryCreateCall(aliceId, "alice-1", bobId, "video", out var callId, out _));

        // Act & Assert: While Ringing, SDP/ICE participant relay is blocked
        Assert.False(manager.TryGetOtherParticipant(callId, aliceId, out _));
        Assert.False(manager.TryGetOtherParticipant(callId, bobId, out _));

        // Act & Assert: After Accept, relay is enabled for both participants
        Assert.True(manager.TryAcceptCall(callId, bobId, "bob-1", out _, out _));
        Assert.True(manager.TryGetOtherParticipant(callId, aliceId, out var peerForAlice));
        Assert.Equal(bobId, peerForAlice);
    }
}
