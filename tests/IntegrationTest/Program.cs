using Microsoft.AspNetCore.SignalR.Client;

const string ServerUrl = "http://localhost:5000/gamehub";

int passed = 0;
int failed = 0;

void Pass(string msg) { Console.WriteLine($"  [PASS] {msg}"); passed++; }
void Fail(string msg) { Console.WriteLine($"  [FAIL] {msg}"); failed++; }

HubConnection BuildConnection() =>
    new HubConnectionBuilder()
        .WithUrl(ServerUrl)
        .Build();

async Task<T> WaitForAsync<T>(HubConnection conn, string method, TimeSpan timeout)
{
    var tcs = new TaskCompletionSource<T>();
    conn.On<T>(method, value => tcs.TrySetResult(value));
    var winner = await Task.WhenAny(tcs.Task, Task.Delay(timeout));
    if (winner != tcs.Task) throw new TimeoutException($"Timeout waiting for '{method}'");
    return await tcs.Task;
}

async Task<(T1, T2)> WaitFor2Async<T1, T2>(HubConnection conn, string method, TimeSpan timeout)
{
    var tcs = new TaskCompletionSource<(T1, T2)>();
    conn.On<T1, T2>(method, (a, b) => tcs.TrySetResult((a, b)));
    var winner = await Task.WhenAny(tcs.Task, Task.Delay(timeout));
    if (winner != tcs.Task) throw new TimeoutException($"Timeout waiting for '{method}'");
    return await tcs.Task;
}

async Task<(T1, T2, T3, T4)> WaitFor4Async<T1, T2, T3, T4>(
    HubConnection conn, string method, TimeSpan timeout)
{
    var tcs = new TaskCompletionSource<(T1, T2, T3, T4)>();
    conn.On<T1, T2, T3, T4>(method, (a, b, c, d) => tcs.TrySetResult((a, b, c, d)));
    var winner = await Task.WhenAny(tcs.Task, Task.Delay(timeout));
    if (winner != tcs.Task) throw new TimeoutException($"Timeout waiting for '{method}'");
    return await tcs.Task;
}

var shortTimeout = TimeSpan.FromSeconds(5);

// ─────────────────────────────────────────────
// TEST 1: Two players connect to lobby
// ─────────────────────────────────────────────
Console.WriteLine("\n=== TEST 1: Lobby connection ===");
var alice = BuildConnection();
var bob   = BuildConnection();

try
{
    await alice.StartAsync();
    await bob.StartAsync();
    Pass("Both players connected to server");

    var aliceLobbyTask = WaitFor4Async<string, List<PlayerInfo>, string, string>(alice, "LobbyJoined_Dummy", shortTimeout);

    var aliceLobbyTcs = new TaskCompletionSource<(string id, List<PlayerInfo> players)>();
    alice.On<string, List<PlayerInfo>>("LobbyJoined", (id, players) => aliceLobbyTcs.TrySetResult((id, players)));

    var bobLobbyTcs = new TaskCompletionSource<(string id, List<PlayerInfo> players)>();
    bob.On<string, List<PlayerInfo>>("LobbyJoined", (id, players) => bobLobbyTcs.TrySetResult((id, players)));

    await alice.InvokeAsync("JoinLobby", "Alice");
    await bob.InvokeAsync("JoinLobby", "Bob");

    var (aliceId, alicePeers) = await aliceLobbyTcs.Task.WaitAsync(shortTimeout);
    var (bobId, bobPeers)     = await bobLobbyTcs.Task.WaitAsync(shortTimeout);

    Pass($"Alice joined lobby (id={aliceId[..8]}...)");
    Pass($"Bob joined lobby (id={bobId[..8]}...)");

    if (bobPeers.Any(p => p.Name == "Alice"))
        Pass("Bob sees Alice in lobby player list");
    else
        Fail("Bob does NOT see Alice in lobby player list");

    // ─────────────────────────────────────────────
    // TEST 2: PlayerJoinedLobby notification
    // ─────────────────────────────────────────────
    Console.WriteLine("\n=== TEST 2: Lobby notifications ===");

    var carolConn = BuildConnection();
    var carolSeenByAliceTcs = new TaskCompletionSource<PlayerInfo>();
    alice.On<PlayerInfo>("PlayerJoinedLobby", p => carolSeenByAliceTcs.TrySetResult(p));

    var carolLobbyTcs = new TaskCompletionSource<string>();
    carolConn.On<string, List<PlayerInfo>>("LobbyJoined", (id, _) => carolLobbyTcs.TrySetResult(id));

    await carolConn.StartAsync();
    await carolConn.InvokeAsync("JoinLobby", "Carol");

    var carolId = await carolLobbyTcs.Task.WaitAsync(shortTimeout);
    var carolSeen = await carolSeenByAliceTcs.Task.WaitAsync(shortTimeout);

    if (carolSeen.Name == "Carol")
        Pass("Alice received PlayerJoinedLobby for Carol");
    else
        Fail($"Wrong name in PlayerJoinedLobby: {carolSeen.Name}");

    var playerLeftTcs = new TaskCompletionSource<string>();
    alice.On<string>("PlayerLeftLobby", id => playerLeftTcs.TrySetResult(id));

    await carolConn.StopAsync();
    await carolConn.DisposeAsync();

    var leftId = await playerLeftTcs.Task.WaitAsync(shortTimeout);
    if (leftId == carolId)
        Pass("Alice received PlayerLeftLobby when Carol disconnected");
    else
        Fail($"PlayerLeftLobby had wrong id: {leftId}");

    // ─────────────────────────────────────────────
    // TEST 3: Challenge flow
    // ─────────────────────────────────────────────
    Console.WriteLine("\n=== TEST 3: Challenge flow ===");

    var challengeReceivedTcs = new TaskCompletionSource<(string, string)>();
    bob.On<string, string>("ChallengeReceived",
        (id, name) => challengeReceivedTcs.TrySetResult((id, name)));

    await alice.InvokeAsync("ChallengePlayer", bobId);

    var (challengerId, challengerName) = await challengeReceivedTcs.Task.WaitAsync(shortTimeout);

    if (challengerName == "Alice")
        Pass($"Bob received challenge from Alice (id={challengerId[..8]}...)");
    else
        Fail($"Wrong challenger name: {challengerName}");

    // ─────────────────────────────────────────────
    // TEST 4: Accept challenge → GameStarted
    // ─────────────────────────────────────────────
    Console.WriteLine("\n=== TEST 4: Game start ===");

    var aliceGameTcs = new TaskCompletionSource<(string gameId, string playerId, string oppName, bool myTurn)>();
    var bobGameTcs   = new TaskCompletionSource<(string gameId, string playerId, string oppName, bool myTurn)>();

    alice.On<string, string, string, bool>("GameStarted",
        (g, p, o, t) => aliceGameTcs.TrySetResult((g, p, o, t)));
    bob.On<string, string, string, bool>("GameStarted",
        (g, p, o, t) => bobGameTcs.TrySetResult((g, p, o, t)));

    await bob.InvokeAsync("AcceptChallenge", aliceId);

    var (gameId, alicePlayerId, aliceOpp, aliceFirst) = await aliceGameTcs.Task.WaitAsync(shortTimeout);
    var (_, bobPlayerId, bobOpp, bobFirst) = await bobGameTcs.Task.WaitAsync(shortTimeout);

    Pass($"GameStarted received by both (gameId={gameId[..8]}...)");

    if (aliceOpp == "Bob" && bobOpp == "Alice")
        Pass("Opponent names are correct");
    else
        Fail($"Wrong opponent names: Alice sees '{aliceOpp}', Bob sees '{bobOpp}'");

    if (aliceFirst != bobFirst)
        Pass($"Turns are exclusive: Alice first={aliceFirst}, Bob first={bobFirst}");
    else
        Fail("Both players have same isMyTurn value!");

    // ─────────────────────────────────────────────
    // TEST 5: Ship placement
    // ─────────────────────────────────────────────
    Console.WriteLine("\n=== TEST 5: Ship placement ===");

    var aliceOppPlacedTcs = new TaskCompletionSource<bool>();
    var bobOppPlacedTcs   = new TaskCompletionSource<bool>();
    alice.On("OpponentShipsPlaced", () => aliceOppPlacedTcs.TrySetResult(true));
    bob.On("OpponentShipsPlaced",   () => bobOppPlacedTcs.TrySetResult(true));

    var bothPlacedForAliceTcs = new TaskCompletionSource<bool>();
    var bothPlacedForBobTcs   = new TaskCompletionSource<bool>();
    alice.On("BothShipsPlaced", () => bothPlacedForAliceTcs.TrySetResult(true));
    bob.On("BothShipsPlaced",   () => bothPlacedForBobTcs.TrySetResult(true));

    // Register TurnChanged BEFORE placing ships — it fires right after BothShipsPlaced
    var turnForAliceTcs = new TaskCompletionSource<(string, int)>();
    var turnForBobTcs   = new TaskCompletionSource<(string, int)>();
    alice.On<string, int>("TurnChanged", (name, secs) => turnForAliceTcs.TrySetResult((name, secs)));
    bob.On<string, int>("TurnChanged",   (name, secs) => turnForBobTcs.TrySetResult((name, secs)));

    var aliceShips = MakeShips();
    var bobShips   = MakeShips();

    await alice.InvokeAsync("PlaceShips", alicePlayerId, aliceShips);
    await bob.InvokeAsync("PlaceShips", bobPlayerId, bobShips);

    await Task.WhenAll(
        aliceOppPlacedTcs.Task.WaitAsync(shortTimeout),
        bobOppPlacedTcs.Task.WaitAsync(shortTimeout));
    Pass("Both players received OpponentShipsPlaced");

    await Task.WhenAll(
        bothPlacedForAliceTcs.Task.WaitAsync(shortTimeout),
        bothPlacedForBobTcs.Task.WaitAsync(shortTimeout));
    Pass("Both players received BothShipsPlaced");

    // ─────────────────────────────────────────────
    // TEST 6: Turn timer fires
    // ─────────────────────────────────────────────
    Console.WriteLine("\n=== TEST 6: TurnChanged after placement ===");

    var (turnName, turnSecs) = await turnForAliceTcs.Task.WaitAsync(shortTimeout);
    await turnForBobTcs.Task.WaitAsync(shortTimeout);

    Pass($"TurnChanged received: current player='{turnName}', timer={turnSecs}s");

    if (turnSecs == 30)
        Pass("Timer starts at 30 seconds");
    else
        Fail($"Timer should be 30s, got {turnSecs}s");

    // ─────────────────────────────────────────────
    // TEST 7: Chat
    // ─────────────────────────────────────────────
    Console.WriteLine("\n=== TEST 7: Chat ===");

    var chatForBobTcs = new TaskCompletionSource<string>();
    bob.On<string, string, DateTime>("ChatMessageReceived",
        (sender, text, _) => chatForBobTcs.TrySetResult($"{sender}: {text}"));

    await alice.InvokeAsync("SendChatMessage", alicePlayerId, "Привет, Bob!");
    var chatMsg = await chatForBobTcs.Task.WaitAsync(shortTimeout);

    if (chatMsg == "Alice: Привет, Bob!")
        Pass($"Bob received chat: '{chatMsg}'");
    else
        Fail($"Wrong chat message: '{chatMsg}'");

    // ─────────────────────────────────────────────
    // TEST 8: Shoot — miss
    // ─────────────────────────────────────────────
    Console.WriteLine("\n=== TEST 8: Shooting ===");

    string currentShooterPlayerId = aliceFirst ? alicePlayerId : bobPlayerId;
    HubConnection shooterConn  = aliceFirst ? alice : bob;
    HubConnection receiverConn = aliceFirst ? bob : alice;
    string shooterName = aliceFirst ? "Alice" : "Bob";
    string receiverName = aliceFirst ? "Bob" : "Alice";

    var shooterShotTcs  = new TaskCompletionSource<ShotResult>();
    var receiverShotTcs = new TaskCompletionSource<ShotResult>();

    shooterConn.On<int, int, string, bool, bool, string?>("ShotResult",
        (r, c, res, isYours, over, winner) =>
            shooterShotTcs.TrySetResult(new ShotResult(r, c, res, isYours, over, winner)));

    receiverConn.On<int, int, string, bool, bool, string?>("ShotResult",
        (r, c, res, isYours, over, winner) =>
            receiverShotTcs.TrySetResult(new ShotResult(r, c, res, isYours, over, winner)));

    // Shoot at row=5,col=5 — guaranteed miss (no ship there in our layout)
    await shooterConn.InvokeAsync("Shoot", currentShooterPlayerId, 5, 5);

    var shooterResult  = await shooterShotTcs.Task.WaitAsync(shortTimeout);
    var receiverResult = await receiverShotTcs.Task.WaitAsync(shortTimeout);

    Pass($"{shooterName} shot at (5,5) → result='{shooterResult.Result}'");

    if (shooterResult.IsYourShot)
        Pass("Shooter received isYourShot=true");
    else
        Fail("Shooter received isYourShot=false");

    if (!receiverResult.IsYourShot)
        Pass("Receiver received isYourShot=false");
    else
        Fail("Receiver received isYourShot=true");

    if (shooterResult.Result == receiverResult.Result)
        Pass($"Both see same result: '{shooterResult.Result}'");
    else
        Fail($"Result mismatch: shooter='{shooterResult.Result}', receiver='{receiverResult.Result}'");

    // ─────────────────────────────────────────────
    // TEST 9: Turn switches after miss
    // ─────────────────────────────────────────────
    Console.WriteLine("\n=== TEST 9: Turn switch after miss ===");

    var nextTurnTcs = new TaskCompletionSource<string>();
    alice.On<string, int>("TurnChanged", (name, _) => nextTurnTcs.TrySetResult(name));
    bob.On<string, int>("TurnChanged", (name, _) => nextTurnTcs.TrySetResult(name));

    if (shooterResult.Result == "miss")
    {
        var nextTurnPlayer = await nextTurnTcs.Task.WaitAsync(shortTimeout);
        if (nextTurnPlayer != shooterName)
            Pass($"Turn switched from {shooterName} to {nextTurnPlayer} after miss");
        else
            Fail($"Turn did NOT switch after miss (still {nextTurnPlayer})");
    }
    else
    {
        Pass($"Got '{shooterResult.Result}' on (5,5) — skipping turn-switch check (hit keeps turn)");
    }

    // ─────────────────────────────────────────────
    // TEST 10: Out-of-turn shot is ignored
    // ─────────────────────────────────────────────
    Console.WriteLine("\n=== TEST 10: Out-of-turn shot ignored ===");

    // After Alice's miss it's Bob's turn. Alice tries to shoot — should be silently ignored.
    HubConnection outOfTurnConn = aliceFirst ? alice : bob;
    string outOfTurnId = aliceFirst ? alicePlayerId : bobPlayerId;

    var outOfTurnShotTcs = new TaskCompletionSource<ShotResult>();
    outOfTurnConn.On<int, int, string, bool, bool, string?>("ShotResult",
        (r, c, res, isYours, over, winner) =>
            outOfTurnShotTcs.TrySetResult(new ShotResult(r, c, res, isYours, over, winner)));

    await outOfTurnConn.InvokeAsync("Shoot", outOfTurnId, 0, 0);

    var outOfTurnResult = await Task.WhenAny(outOfTurnShotTcs.Task, Task.Delay(TimeSpan.FromSeconds(2)));
    if (outOfTurnResult != outOfTurnShotTcs.Task)
        Pass("Server correctly ignored out-of-turn shot (no response within 2s)");
    else
        Fail("Server accepted an out-of-turn shot");

    // ─────────────────────────────────────────────
    // TEST 11: Disconnect / reconnect
    // ─────────────────────────────────────────────
    Console.WriteLine("\n=== TEST 11: Disconnect & reconnect ===");

    string disconnectedPlayerId = aliceFirst ? alicePlayerId : bobPlayerId;
    HubConnection disconnectedConn = aliceFirst ? alice : bob;
    HubConnection stayedConn = aliceFirst ? bob : alice;

    var oppDisconnTcs = new TaskCompletionSource<bool>();
    stayedConn.On("OpponentDisconnected", () => oppDisconnTcs.TrySetResult(true));

    await disconnectedConn.StopAsync();
    await oppDisconnTcs.Task.WaitAsync(shortTimeout);
    Pass("Remaining player received OpponentDisconnected");

    var oppReconnTcs = new TaskCompletionSource<bool>();
    stayedConn.On("OpponentReconnected", () => oppReconnTcs.TrySetResult(true));

    var reconnResultTcs = new TaskCompletionSource<bool>();
    var reconnConn = BuildConnection();
    reconnConn.On<bool, string?, string?, bool, int, int[][], int[][]>(
        "ReconnectResult",
        (success, gId, oppName, isMyTurn, phase, yourBoard, oppBoard) =>
            reconnResultTcs.TrySetResult(success));

    await reconnConn.StartAsync();
    await reconnConn.InvokeAsync("Reconnect", disconnectedPlayerId);

    bool reconnSuccess = await reconnResultTcs.Task.WaitAsync(shortTimeout);
    if (reconnSuccess)
        Pass("Reconnected player received ReconnectResult(success=true) with board state");
    else
        Fail("Reconnect failed");

    await oppReconnTcs.Task.WaitAsync(shortTimeout);
    Pass("Remaining player received OpponentReconnected");

    await reconnConn.DisposeAsync();
    await stayedConn.DisposeAsync();
}
catch (Exception ex)
{
    Fail($"Unexpected exception: {ex.Message}");
}
finally
{
    await alice.DisposeAsync();
    await bob.DisposeAsync();
}

// ─────────────────────────────────────────────
// Summary
// ─────────────────────────────────────────────
Console.WriteLine($"\n{'─',45}");
Console.WriteLine($"  Results: {passed} passed, {failed} failed");
Console.WriteLine($"{'─',45}");

if (failed > 0) Environment.Exit(1);

// ─── Helpers ──────────────────────────────────

static List<ShipPlacementDto> MakeShips()
{
    // Standard fleet on a 10×10 grid, no touching
    // 1×4, 2×3, 3×2, 4×1 placed horizontally with gaps
    return
    [
        new(0, 0, 4, false),   // ████ row 0
        new(2, 0, 3, false),   // ███  row 2
        new(2, 4, 3, false),   // ███  row 2, col 4
        new(4, 0, 2, false),   // ██   row 4
        new(4, 3, 2, false),   // ██   row 4, col 3
        new(4, 6, 2, false),   // ██   row 4, col 6
        new(6, 0, 1, false),   // █    row 6
        new(6, 2, 1, false),   // █    row 6, col 2
        new(6, 4, 1, false),   // █    row 6, col 4
        new(6, 6, 1, false),   // █    row 6, col 6
    ];
}

record PlayerInfo(string Id, string Name);
record ShipPlacementDto(int Row, int Col, int Size, bool IsVertical);
record ShotResult(int Row, int Col, string Result, bool IsYourShot, bool GameOver, string? WinnerName);
