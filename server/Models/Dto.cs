namespace Server.Models;

public record PlayerInfoDto(string Id, string Name);

public record ChallengeDto(string ChallengerId, string ChallengerName);

public record GameStartDto(
    string GameId,
    string YourPlayerId,
    string OpponentName,
    bool IsYourTurn
);

public record ShotResultDto(
    int Row,
    int Col,
    string Result,
    bool IsYourShot,
    bool GameOver,
    string? WinnerName
);

public record ChatMessageDto(string SenderName, string Text, DateTime SentAt);

public record TurnDto(string CurrentPlayerName, int SecondsLeft);

public record ReconnectResultDto(
    bool Success,
    string? GameId,
    string? OpponentName,
    bool IsYourTurn,
    GamePhase Phase,
    int[][] YourBoard,
    int[][] OpponentBoard
);
