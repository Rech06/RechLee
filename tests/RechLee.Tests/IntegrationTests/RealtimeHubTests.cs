using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using RechLee.Application.DTOs.Auth;
using RechLee.Application.DTOs.Messages;
using RechLee.Application.DTOs.Realtime;

namespace RechLee.Tests.IntegrationTests;

/// <summary>
/// SignalR ChatHub kimlik doğrulama, gerçek zamanlı DM olayları, WebRTC sinyalleşme, IDOR ve Render/Vercel CORS+Proxy entegrasyon testlerini çalıştırır.
/// </summary>
public sealed class RealtimeHubTests
{
    private static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly TimeSpan _eventTimeout = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task ChatHub_AnonymousShouldReturn401_AndQueryAccessTokenShouldConnect()
    {
        using var factory = new RechLeeWebApplicationFactory();
        using var client = factory.CreateClient();

        // 1. Anonim bağlantı denemesi -> 401 Unauthorized
        await using var anonymousHub = CreateHubConnection(factory, accessToken: null);
        var unauthorizedEx = await Assert.ThrowsAsync<HttpRequestException>(() => anonymousHub.StartAsync());
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorizedEx.StatusCode);

        // 2. ?access_token=... ile başarılı bağlantı
        var alice = await RegisterUserAsync(client, "alice_hub1", "alicehub1@rechlee.local", "Alice Hub1");
        await using var aliceHub = CreateHubConnection(factory, alice.AccessToken);
        await aliceHub.StartAsync();

        Assert.Equal(HubConnectionState.Connected, aliceHub.State);
    }

    [Fact]
    public async Task DirectMessages_RestSendAndMarkRead_ShouldPushRealtimeEvents()
    {
        using var factory = new RechLeeWebApplicationFactory();
        using var client = factory.CreateClient();

        var alice = await RegisterUserAsync(client, "alice_rt_dm", "alicertdm@rechlee.local", "Alice RT");
        var bob = await RegisterUserAsync(client, "bob_rt_dm", "bobrtdm@rechlee.local", "Bob RT");

        await using var aliceHub = CreateHubConnection(factory, alice.AccessToken);
        await using var aliceSecondTabHub = CreateHubConnection(factory, alice.AccessToken);
        await using var bobHub = CreateHubConnection(factory, bob.AccessToken);

        var bobReceivedTcs = new TaskCompletionSource<MessageDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        var aliceTab2ReceivedTcs = new TaskCompletionSource<MessageDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        var aliceReadTcs = new TaskCompletionSource<MessagesReadNotificationDto>(TaskCreationOptions.RunContinuationsAsynchronously);

        bobHub.On<MessageDto>("ReceiveMessage", msg => bobReceivedTcs.TrySetResult(msg));
        aliceSecondTabHub.On<MessageDto>("ReceiveMessage", msg => aliceTab2ReceivedTcs.TrySetResult(msg));
        aliceHub.On<MessagesReadNotificationDto>("MessagesRead", evt => aliceReadTcs.TrySetResult(evt));

        await aliceHub.StartAsync();
        await aliceSecondTabHub.StartAsync();
        await bobHub.StartAsync();

        // 1. Alice REST üzerinden Bob'a mesaj gönderir
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", alice.AccessToken);
        var sendResp = await client.PostAsJsonAsync(
            "/api/v1/messages",
            new SendMessageRequest(bob.User.Id, "Merhaba SignalR!"));
        Assert.Equal(HttpStatusCode.Created, sendResp.StatusCode);

        var createdMessage = await sendResp.Content.ReadFromJsonAsync<MessageDto>(_jsonOptions);
        Assert.NotNull(createdMessage);

        var bobReceived = await bobReceivedTcs.Task.WaitAsync(_eventTimeout);
        var aliceTab2Received = await aliceTab2ReceivedTcs.Task.WaitAsync(_eventTimeout);

        Assert.Equal(createdMessage.Id, bobReceived.Id);
        Assert.Equal(createdMessage.ConversationId, bobReceived.ConversationId);
        Assert.Equal(alice.User.Id, bobReceived.SenderId);
        Assert.Equal(bob.User.Id, bobReceived.RecipientId);
        Assert.Equal("Merhaba SignalR!", bobReceived.Content);

        Assert.Equal(createdMessage.Id, aliceTab2Received.Id);

        // 2. Bob REST üzerinden sohbeti okundu olarak işaretler -> Alice MessagesRead alır
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bob.AccessToken);
        var readResp = await client.PostAsync(
            $"/api/v1/messages/conversations/{createdMessage.ConversationId}/read",
            content: null);
        Assert.Equal(HttpStatusCode.OK, readResp.StatusCode);

        var readNotification = await aliceReadTcs.Task.WaitAsync(_eventTimeout);
        Assert.Equal(createdMessage.ConversationId, readNotification.ConversationId);
        Assert.Equal(bob.User.Id, readNotification.ReaderUserId);
    }

    [Fact]
    public async Task WebRtcCallFlow_StartAcceptOfferAnswerIceAndEnd_ShouldRelayAllSignals()
    {
        using var factory = new RechLeeWebApplicationFactory();
        using var client = factory.CreateClient();

        var alice = await RegisterUserAsync(client, "alice_rtc", "alicertc@rechlee.local", "Alice RTC");
        var bob = await RegisterUserAsync(client, "bob_rtc", "bobrtc@rechlee.local", "Bob RTC");

        await using var aliceHub = CreateHubConnection(factory, alice.AccessToken);
        await using var bobHub = CreateHubConnection(factory, bob.AccessToken);

        var incomingCallTcs = new TaskCompletionSource<IncomingCallDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        var callAcceptedTcs = new TaskCompletionSource<CallAcceptedDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        var receiveOfferTcs = new TaskCompletionSource<WebRtcSdpDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        var receiveAnswerTcs = new TaskCompletionSource<WebRtcSdpDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        var receiveIceTcs = new TaskCompletionSource<WebRtcIceCandidateDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        var callEndedTcs = new TaskCompletionSource<CallEndedDto>(TaskCreationOptions.RunContinuationsAsynchronously);

        bobHub.On<IncomingCallDto>("IncomingCall", dto => incomingCallTcs.TrySetResult(dto));
        aliceHub.On<CallAcceptedDto>("CallAccepted", dto => callAcceptedTcs.TrySetResult(dto));
        bobHub.On<WebRtcSdpDto>("ReceiveOffer", dto => receiveOfferTcs.TrySetResult(dto));
        aliceHub.On<WebRtcSdpDto>("ReceiveAnswer", dto => receiveAnswerTcs.TrySetResult(dto));
        bobHub.On<WebRtcIceCandidateDto>("ReceiveIceCandidate", dto => receiveIceTcs.TrySetResult(dto));
        bobHub.On<CallEndedDto>("CallEnded", dto => callEndedTcs.TrySetResult(dto));

        await aliceHub.StartAsync();
        await bobHub.StartAsync();

        // 1. StartCall -> IncomingCall
        var startResult = await aliceHub.InvokeAsync<StartCallResultDto>("StartCall", bob.User.Id, "VIDEO");
        Assert.False(string.IsNullOrWhiteSpace(startResult.CallId));
        Assert.Equal(bob.User.Id, startResult.RecipientId);
        Assert.Equal("video", startResult.CallType);

        var incoming = await incomingCallTcs.Task.WaitAsync(_eventTimeout);
        Assert.Equal(startResult.CallId, incoming.CallId);
        Assert.Equal("video", incoming.CallType);
        Assert.Equal(alice.User.Id, incoming.Caller.Id);
        Assert.Equal("alice_rtc", incoming.Caller.UserName);

        // 2. AcceptCall -> CallAccepted
        await bobHub.InvokeAsync("AcceptCall", startResult.CallId);
        var accepted = await callAcceptedTcs.Task.WaitAsync(_eventTimeout);
        Assert.Equal(startResult.CallId, accepted.CallId);
        Assert.Equal(bob.User.Id, accepted.AcceptedByUserId);

        // 3. SendOffer -> ReceiveOffer
        const string offerSdp = "v=0\r\no=- 111 2 IN IP4 127.0.0.1\r\ns=RechLeeOffer\r\n";
        await aliceHub.InvokeAsync("SendOffer", startResult.CallId, offerSdp);
        var receivedOffer = await receiveOfferTcs.Task.WaitAsync(_eventTimeout);
        Assert.Equal(startResult.CallId, receivedOffer.CallId);
        Assert.Equal(alice.User.Id, receivedOffer.FromUserId);
        Assert.Equal(offerSdp, receivedOffer.Sdp);

        // 4. SendAnswer -> ReceiveAnswer
        const string answerSdp = "v=0\r\no=- 222 2 IN IP4 127.0.0.1\r\ns=RechLeeAnswer\r\n";
        await bobHub.InvokeAsync("SendAnswer", startResult.CallId, answerSdp);
        var receivedAnswer = await receiveAnswerTcs.Task.WaitAsync(_eventTimeout);
        Assert.Equal(startResult.CallId, receivedAnswer.CallId);
        Assert.Equal(bob.User.Id, receivedAnswer.FromUserId);
        Assert.Equal(answerSdp, receivedAnswer.Sdp);

        // 5. SendIceCandidate -> ReceiveIceCandidate
        const string iceCandidate = "{\"candidate\":\"candidate:0 1 UDP 2122252543 192.0.2.10 54321 typ host\",\"sdpMid\":\"0\"}";
        await aliceHub.InvokeAsync("SendIceCandidate", startResult.CallId, iceCandidate);
        var receivedIce = await receiveIceTcs.Task.WaitAsync(_eventTimeout);
        Assert.Equal(startResult.CallId, receivedIce.CallId);
        Assert.Equal(alice.User.Id, receivedIce.FromUserId);
        Assert.Equal(iceCandidate, receivedIce.Candidate);

        // 6. EndCall -> CallEnded
        await aliceHub.InvokeAsync("EndCall", startResult.CallId);
        var ended = await callEndedTcs.Task.WaitAsync(_eventTimeout);
        Assert.Equal(startResult.CallId, ended.CallId);
        Assert.Equal(alice.User.Id, ended.EndedByUserId);
    }

    [Fact]
    public async Task WebRtcCallSecurity_IdorRejectAndDisconnect_ShouldEnforceAuthorizationAndNotifyPeer()
    {
        using var factory = new RechLeeWebApplicationFactory();
        using var client = factory.CreateClient();

        var alice = await RegisterUserAsync(client, "alice_idor", "aliceidor@rechlee.local", "Alice IDOR");
        var bob = await RegisterUserAsync(client, "bob_idor", "bobidor@rechlee.local", "Bob IDOR");
        var charlie = await RegisterUserAsync(client, "charlie_idor", "charlieidor@rechlee.local", "Charlie IDOR");

        await using var aliceHub = CreateHubConnection(factory, alice.AccessToken);
        await using var bobHub = CreateHubConnection(factory, bob.AccessToken);
        await using var charlieHub = CreateHubConnection(factory, charlie.AccessToken);

        var firstIncomingTcs = new TaskCompletionSource<IncomingCallDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        var callRejectedTcs = new TaskCompletionSource<CallRejectedDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondAcceptedTcs = new TaskCompletionSource<CallAcceptedDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        var disconnectEndedTcs = new TaskCompletionSource<CallEndedDto>(TaskCreationOptions.RunContinuationsAsynchronously);

        bobHub.On<IncomingCallDto>("IncomingCall", dto => firstIncomingTcs.TrySetResult(dto));
        aliceHub.On<CallRejectedDto>("CallRejected", dto => callRejectedTcs.TrySetResult(dto));
        aliceHub.On<CallAcceptedDto>("CallAccepted", dto => secondAcceptedTcs.TrySetResult(dto));
        aliceHub.On<CallEndedDto>("CallEnded", dto => disconnectEndedTcs.TrySetResult(dto));

        await aliceHub.StartAsync();
        await bobHub.StartAsync();
        await charlieHub.StartAsync();

        // 1. Alice Bob'ı arar
        var firstCall = await aliceHub.InvokeAsync<StartCallResultDto>("StartCall", bob.User.Id, "audio");
        await firstIncomingTcs.Task.WaitAsync(_eventTimeout);

        // 2. Üçüncü kişi Charlie'nin aktif callId üzerindeki tüm aksiyonları HubException fırlatır (IDOR koruması)
        await Assert.ThrowsAsync<HubException>(() => charlieHub.InvokeAsync("AcceptCall", firstCall.CallId));
        await Assert.ThrowsAsync<HubException>(() => charlieHub.InvokeAsync("RejectCall", firstCall.CallId));
        await Assert.ThrowsAsync<HubException>(() => charlieHub.InvokeAsync("EndCall", firstCall.CallId));
        await Assert.ThrowsAsync<HubException>(() => charlieHub.InvokeAsync("SendOffer", firstCall.CallId, "v=0\r\n"));

        // 3. Bob aramayı reddeder -> Alice CallRejected alır
        await bobHub.InvokeAsync("RejectCall", firstCall.CallId);
        var rejected = await callRejectedTcs.Task.WaitAsync(_eventTimeout);
        Assert.Equal(firstCall.CallId, rejected.CallId);
        Assert.False(string.IsNullOrWhiteSpace(rejected.Reason));

        // 4. İkinci arama kabul edildikten sonra Bob bağlantıyı koparırsa Alice CallEnded alır
        var secondCall = await aliceHub.InvokeAsync<StartCallResultDto>("StartCall", bob.User.Id, "audio");
        await bobHub.InvokeAsync("AcceptCall", secondCall.CallId);
        await secondAcceptedTcs.Task.WaitAsync(_eventTimeout);

        await bobHub.StopAsync();

        var endedOnDisconnect = await disconnectEndedTcs.Task.WaitAsync(_eventTimeout);
        Assert.Equal(secondCall.CallId, endedOnDisconnect.CallId);
        Assert.Equal(bob.User.Id, endedOnDisconnect.EndedByUserId);
    }

    [Fact]
    public void CorsConfiguration_WhenWildcardOriginProvided_ShouldThrowInvalidOperationException()
    {
        using var factory = new RechLeeWebApplicationFactory()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("Cors:AllowedOrigins:0", "*");
            });

        Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
    }

    [Fact]
    public async Task CorsAndForwardedHeaders_WhenVercelOriginAndRenderProxyHeadersSent_ShouldSucceedWithoutRedirect()
    {
        const string vercelOrigin = "https://rechlee-app.vercel.app";

        using var factory = new RechLeeWebApplicationFactory()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("Cors:AllowedOrigins:0", vercelOrigin);
            });

        using var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/posts");
        request.Headers.Add("Origin", vercelOrigin);
        request.Headers.Add("X-Forwarded-Proto", "https");
        request.Headers.Add("X-Forwarded-For", "203.0.113.42");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.TryGetValues("Access-Control-Allow-Origin", out var allowOrigins));
        Assert.Contains(vercelOrigin, allowOrigins);
        Assert.True(response.Headers.TryGetValues("Access-Control-Allow-Credentials", out var allowCreds));
        Assert.Contains("true", allowCreds);
    }

    private static HubConnection CreateHubConnection(
        RechLeeWebApplicationFactory factory,
        string? accessToken)
    {
        var hubUri = string.IsNullOrWhiteSpace(accessToken)
            ? new Uri(factory.Server.BaseAddress, "/hubs/chat")
            : new Uri(factory.Server.BaseAddress, $"/hubs/chat?access_token={Uri.EscapeDataString(accessToken)}");

        return new HubConnectionBuilder()
            .WithUrl(hubUri, options =>
            {
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.WebSocketFactory = async (context, cancellationToken) =>
                {
                    var webSocketClient = factory.Server.CreateWebSocketClient();
                    return await webSocketClient.ConnectAsync(context.Uri, cancellationToken);
                };
            })
            .Build();
    }

    private static async Task<AuthResponse> RegisterUserAsync(
        HttpClient client,
        string userName,
        string email,
        string displayName)
    {
        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterRequest(userName, email, displayName, "StrongP@ss1"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>(_jsonOptions);
        Assert.NotNull(auth);
        return auth;
    }
}
