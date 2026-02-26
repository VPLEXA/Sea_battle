# Морской бой — сетевая игра

Сетевая реализация классической игры «Морской бой» с чатом, лобби, таймером хода и поддержкой переподключения.

## Технологии

| Часть | Стек |
|-------|------|
| Сервер | ASP.NET Core 9, SignalR |
| Клиент | Avalonia UI 11, MVVM, CommunityToolkit.Mvvm |
| Транспорт | SignalR WebSockets |
| Язык | C# 13, .NET 9 |

## Структура проекта

```
Sea_battle/
├── server/                  # ASP.NET Core сервер
│   ├── Hubs/
│   │   └── GameHub.cs       # SignalR Hub — точка входа всех событий
│   ├── Models/
│   │   ├── Board.cs         # Игровое поле, размещение и обстрел
│   │   ├── Game.cs          # Состояние партии
│   │   ├── Player.cs        # Игрок
│   │   ├── Ship.cs          # Корабль
│   │   ├── CellState.cs     # Состояние клетки
│   │   └── Dto.cs           # DTO для передачи по сети
│   ├── Services/
│   │   ├── LobbyService.cs      # Управление игроками в лобби
│   │   ├── GameService.cs       # Хранение активных партий
│   │   └── TurnTimerService.cs  # Таймер хода (30 сек)
│   └── Program.cs
│
├── client/                  # Avalonia UI клиент
│   ├── Views/
│   │   ├── ConnectView.axaml    # Экран подключения / ввода имени
│   │   ├── LobbyView.axaml      # Лобби, список игроков, вызов на бой
│   │   └── GameView.axaml       # Игровой экран
│   ├── ViewModels/
│   │   ├── ConnectViewModel.cs
│   │   ├── LobbyViewModel.cs
│   │   └── GameViewModel.cs     # Расстановка, стрельба, чат, таймер
│   ├── Services/
│   │   ├── GameHubService.cs    # Обёртка SignalR-клиента
│   │   └── PlayerIdStorage.cs   # Сохранение сессии на диск
│   ├── Models/                  # Клиентские модели
│   └── Converters/
│       └── CellStateToColorConverter.cs
│
└── tests/
    └── IntegrationTest/         # Интеграционные тесты игрового процесса
```

## Запуск

### Требования

- [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9)
- Для запуска сервера без установленного ASP.NET Core runtime — self-contained publish

### Сервер

```bash
# Обычный запуск (требует ASP.NET Core 9 runtime)
dotnet run --project server

# Self-contained (не требует runtime на машине)
dotnet publish server -r linux-x64 --self-contained -o ./publish/server
ASPNETCORE_URLS=http://localhost:5000 ./publish/server/Server
```

Сервер поднимается на `http://localhost:5000`, SignalR Hub доступен по адресу `http://localhost:5000/gamehub`.

### Клиент

```bash
dotnet run --project client
```

Для запуска двух клиентов на одной машине — просто открыть два терминала и запустить команду дважды. Сессии не конфликтуют благодаря привязке к PID процесса.

## Игровые правила

- Поле 10×10, координаты А–К / 1–10
- Стандартный флот: 1 × линкор (4), 2 × крейсер (3), 3 × эсминец (2), 4 × катер (1)
- Корабли не могут касаться друг друга, в том числе по диагонали
- Попадание — ход остаётся у того же игрока
- Промах — ход переходит противнику
- **Таймер хода — 30 секунд.** Не успел выстрелить — проигрываешь

## Функции

- **Лобби** — список онлайн-игроков, отправка и приём вызовов с возможностью отклонить
- **Расстановка кораблей** — клик по своему полю, переключение ориентации (горизонталь/вертикаль), кнопка «Сбросить»
- **Чат** — переписка с противником во время партии
- **Таймер** — отображается у обоих игроков, истечение ведёт к поражению
- **Переподключение** — сессия сохраняется на диск; при перезапуске клиент восстанавливает состояние партии

## Архитектура

```
Клиент A                     Сервер (SignalR)                Клиент B
   │                               │                               │
   │── JoinLobby(name) ──────────► │ ◄────────── JoinLobby(name) ─│
   │◄─ LobbyJoined(id, players) ── │ ──── PlayerJoinedLobby ─────►│
   │                               │                               │
   │── ChallengePlayer(B.id) ─────►│ ──── ChallengeReceived ─────►│
   │◄─────────────────── GameStarted ◄─── AcceptChallenge ────────│
   │                               │                               │
   │── PlaceShips([...]) ─────────►│ ◄────── PlaceShips([...]) ───│
   │◄────────────────── BothShipsPlaced + TurnChanged ────────────►│
   │                               │                               │
   │── Shoot(row, col) ───────────►│ ──── ShotResult ────────────►│
   │◄──────────────────── ShotResult(isYourShot=true) ────────────│
   │                               │                               │
   │           30 сек без хода     │                               │
   │◄───────────── GameTimeout(winner) ──────────────────────────►│
```

Сервер — stateful singleton: `LobbyService` и `GameService` хранят состояние в памяти. Все события идут через `GameHub`. Клиент — чистый MVVM: `GameHubService` транслирует SignalR-события в C# события, на которые подписываются ViewModels.
