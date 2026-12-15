# <img alt="Cubic Bot Logo" src="icons/robot-love.svg" width="40" /> Cubic Bot

[![Build](https://github.com/database64128/CubicBot/actions/workflows/build.yml/badge.svg)](https://github.com/database64128/CubicBot/actions/workflows/build.yml)
[![Release](https://github.com/database64128/CubicBot/actions/workflows/release.yml/badge.svg)](https://github.com/database64128/CubicBot/actions/workflows/release.yml)
[![AUR badge for cubic-bot-telegram-git](https://img.shields.io/aur/version/cubic-bot-telegram-git?label=AUR%20cubic-bot-telegram-git)](https://aur.archlinux.org/packages/cubic-bot-telegram-git/)

A stupid and annoying chatbot for your group chats.

## Features

- Modular architecture: Disable any module you don't need.
- Adaptive design: Detect bot privacy mode and automatically disable incompatible features.
- Easy maintenance: Register enabled commands on startup.

## Modules

### Commands

#### 0. Personal

- `/add_pronouns`: ➕ Add pronouns.
- `/remove_pronouns`: ➖ Remove pronouns.
- `/get_pronouns`: ❤️ Get someone's pronouns by replying to someone's message, or display your own pronoun settings.
- `/set_default_pronouns`: 📛 Set or unset default pronouns for all chats.
- `/set_preferred_pronouns`: 🕶️ Set or unset preferred pronouns for this chat.

#### 1. Common

- `/apologize`: 🥺 Sorry about last night.
- `/chant`: 🗣 Say it out loud!
- `/drink`: 🥤 I'm thirsty!
- `/me`: 🤳 What the hell am I doing?
- `/thank`: 🦃 Reply to or mention the name of the person you would like to thank.
- `/thanks`: 😊 Say thanks to me!
- `/vax`: 💉 This ain't Space Needle!

#### 2. Dice

- `/dice`: 🎲 Dice it!
- `/dart`: 🎯 Oh shoot!
- `/basketball`: 🏀 404 Basket Not Found
- `/soccer`: ⚽ It's your goal!
- `/roll`: 🎰 Feeling unlucky as hell?
- `/bowl`: 🎳 Can you knock them all down?

#### 3. Consent Not Needed

- `/cook`: 😋 Who cooks the best food in the world? Me!
- `/throw`: 🥺 Throw me a bone.
- `/catch`: 😏 Catch me if you can.
- `/force`: ☮️ Use of force not recommended.
- `/touch`: 🥲 No touching.
- `/fuck`: 😍 Feeling horny as fuck?

#### 4. Not A Vegan

- `/eat`: ☃️ Do you want to eat a snowman?

#### 5. Law Enforcement

- `/call_cops`: 📞 Hello, this is 911. What's your emergency?
- `/arrest`: 🚓 Do I still have the right to remain silent?
- `/guilty_or_not`: 🧑‍⚖️ Yes, your honor.
- `/overthrow`: 🏛️ Welcome to Capitol Hill!

#### 6. Public Services

- `/call_ambulance`: 🚑 Busy saving lives?
- `/call_fire_dept`: 🚒 The flames! Beautiful, aren't they?

#### 7. Chinese

- `/interrogate`: 🔫 开门，查水表！

#### 8. Chinese Tasks

- `/ok`: 👌 好的，没问题！
- `/assign`: 📛 交给你了！
- `/unassign`: 💢 不干了！

#### 9. Systemd

- `/systemctl`: `➡️ systemctl <command> [unit]`

#### 10. Query Stats

- `/get_stats`: 📅 View your stats in this chat, or reply to a message to view the sender's stats in this chat.
- `/leaderboard_grass`: 🍀 View grass growth rankings in this chat.
- `/leaderboard_demanding`: 👉 Who's the most demanding person in this chat?
- `/leaderboard_talkative`: 🗣️ Who's the most talkative person in this chat?

### Stats

#### 1. Grass

The Chinese charater "草" is commonly seen in Chinese text messages. It could mean "Damn.", "Shit.", "Fuck!", or simply "Awesome!".

This stats counter counts each individual's usage of "草" in group chats and generates usage rankings. Say it when you feel like it to unlock achievements.

The counter also recognizes common variants and typos like "cao", "艹", "c奥", "c嗷", etc.

#### 2. Command Usage Stats

Counts command usage and generates the demanding leaderboard.

#### 3. Message Counter

Counts text messages and generates the talkative leaderboard.

## Build

Prerequisites: .NET 11 SDK

### Build with Release configuration

```bash
dotnet build -c Release
```

### Publish as framework-dependent

```bash
dotnet publish src/CubicBot.Telegram.LongPolling -c Release
dotnet publish src/CubicBot.Telegram.Webhook -c Release
dotnet publish src/CubicBot.Telegram.Tool -c Release
```

Publish output is written to `artifacts/publish/<project>/release/`, or `release_<runtime identifier>/` for runtime-specific builds. EF Core's runtime model is not compatible with trimming or Native AOT; do not enable either for these applications.

### Publish as self-contained for Linux x64

```bash
dotnet publish src/CubicBot.Telegram.LongPolling -c Release \
    -p:PublishSingleFile=true \
    -p:DebuggerSupport=false \
    -p:EnableUnsafeBinaryFormatterSerialization=false \
    -p:EnableUnsafeUTF7Encoding=false \
    -p:InvariantGlobalization=true \
    -r linux-x64 --self-contained
dotnet publish src/CubicBot.Telegram.Webhook -c Release \
    -p:PublishSingleFile=true \
    -p:DebuggerSupport=false \
    -p:EnableUnsafeBinaryFormatterSerialization=false \
    -p:EnableUnsafeUTF7Encoding=false \
    -p:InvariantGlobalization=true \
    -r linux-x64 --self-contained
dotnet publish src/CubicBot.Telegram.Tool -c Release \
    -p:PublishSingleFile=true \
    -p:DebuggerSupport=false \
    -p:EnableUnsafeBinaryFormatterSerialization=false \
    -p:EnableUnsafeUTF7Encoding=false \
    -p:InvariantGlobalization=true \
    -r linux-x64 --self-contained
```

## Configuration

Configuration uses standard .NET `appsettings.json` (and environment-specific overrides such as `appsettings.Production.json` or `appsettings.systemd.json`), environment variables, and command-line arguments:

- `ConnectionStrings:BotDatabase`: SQLite connection string (default: `Data Source=data.db`).
- `Bot:BotToken`: Telegram bot token (required).
- `Bot:EnableCommands` / `Bot:EnableStats`: Top-level module switches.
- `Bot:Commands:*`: Per-command-module switches (`EnablePersonal`, `EnableCommon`, `EnableDice`, `EnableConsentNotNeeded`, `EnableNonVegan`, `EnableLawEnforcement`, `EnablePublicServices`, `EnableChinese`, `EnableChineseTasks`, `EnableSystemd`).
- `Bot:Stats:*`: Per-stats-collector switches (`EnableGrass`, `EnableCommandStats`, `EnableMessageCounter`, `EnableTwoTripleThree`, `EnableParenthesisEnclosure`).
- `Webhook:*` (`CubicBot.Telegram.Webhook` only): `RoutePattern`, `Url`, and `SecretToken` (when configured, incoming requests must present a matching `X-Telegram-Bot-Api-Secret-Token` header; generate one with `cubic-bot-telegram-tool webhook generate-secret-token`).

Standard .NET overrides apply, for example `Bot__BotToken=...` or `ConnectionStrings__BotDatabase="Data Source=/var/lib/cubicbot/data.db"` as environment variables, or `--Bot:BotToken=...` on the command line.

## Data storage and migration

Statistics and pronouns are stored in SQLite using EF Core with WAL journaling and connection pooling. The default database is `data.db` in the working directory, configured via `ConnectionStrings:BotDatabase`. The SQLite schema is versioned and unsupported versions are rejected. Run only one bot instance against a database at a time.

The bot loads and updates tracked user, group and pronoun records directly; leaderboard rankings query only the requested group's rows via the `(GroupId, UserId)` primary key without loading other groups or maintaining per-column secondary indexes. Legacy JSON data types and conversion live in `CubicBot.Telegram.Legacy`.

Updates are processed concurrently while database reads/writes for each message are serialized briefly before awaiting Telegram API calls. Incoming updates are queued in memory and may already be acknowledged to Telegram before processing, so an abrupt shutdown can lose queued updates.

To upgrade an existing installation, stop the bot, back up `data.json`, and run the tool from the bot's working directory:

```console
$ cubic-bot-telegram-tool data migrate
```

Use `--json` and `--database` to select other paths. The destination must not exist; the import upgrades supported legacy versions without modifying the JSON file and publishes the database only after a successful import. Update `ConnectionStrings:BotDatabase` if the destination is not `data.db`. Verify the migrated data before restarting. The bot refuses to create a fresh database alongside an unmigrated `data.json`. Keep backups of both the JSON and the SQLite database. For SQLite backups, stop the bot or use SQLite's online backup API.

## Usage

```console
# Set bot token and start bot in long polling mode.
$ cubic-bot-telegram-long-polling --Bot:BotToken="1234567:4TT8bAc8GHUspu3ERYn-KGcvsvGB9u_n4ddy"

# Generate a webhook secret token.
$ cubic-bot-telegram-tool webhook generate-secret-token

# Or start bot in webhook mode (after configuring appsettings.json).
$ cubic-bot-telegram-webhook
```

## License

- This project is licensed under [GPLv3](LICENSE).
- The icons are from [Material Design Icons](https://materialdesignicons.com/) and are licensed under the [Pictogrammers Free License](https://dev.materialdesignicons.com/license).
- [`System.CommandLine`](https://github.com/dotnet/command-line-api) is licensed under the MIT license.
- [`Telegram.Bot`](https://github.com/TelegramBots/Telegram.Bot) and [`Telegram.Bot.Extensions.Polling`](https://github.com/TelegramBots/Telegram.Bot.Extensions.Polling) are licensed under the MIT license.

© 2024 database64128
