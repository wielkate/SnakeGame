# 🐍 SnakeGame

![CI](https://github.com/wielkate/SnakeGame/actions/workflows/ci.yml/badge.svg)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

A C# (.NET 10) command-line Snake game for Windows, macOS and Linux, with AI-assisted setup via structured JSON output, alongside plain command-line options.

```bash
snake-game set openrouter-api-key   # once, the key is asked for
snake-game play --ai-typing         # describe the game you want
```

> *"Hi, I think I am great at Snake Game, so I want to play a hard level - fast with minimal numbers of fruits. I really like boa. I don't care about board style but make it horizontal"*
> 
> → green snake, fast speed, 1 fruit, horizontal board


![Snake Game](docs/play.gif)

## What this project practices

| Problem                          | What the project does                                            |
|----------------------------------|------------------------------------------------------------------|
| Free text must be a valid config | Structured JSON output built from `GameSettings`                 | 
| Prompt injection                 | Separate instruction and user fields                             |
| Bad model output                 | Lenient parse, range clamping, fallback to defaults              |
| Networks and quotas fail         | Retry timeouts, dropped connections                              |
| Offline testing                  | Fake HTTP handler in tests                                       |
| Output variance                  | Multi-run evals tracking pass rate, flaky cases, and consistency |
| Multi-turn drift                 | Scripted chat evals: changed minds, small talk, unasked settings |
| Latency and cost                 | Tracked                                                          |                              
| Model comparison                 | Runs identical cases per model                                   |

## Features

- Keyboard-only gameplay in the terminal (arrow keys; Ctrl+C quits), on Windows, macOS and Linux
- Three ways to set up a game: by hand (`--manual`), an AI chat (`--ai-typing`) or talking to it (`--ai-voice`), or pick in the menu
- AI setup is a chat that asks about what is still open; the game starts by itself once all six topics are settled
- Voice: the microphone is always open, you speak, pause, and Snake answers aloud (OpenRouter free models `fish-audio/transcribe-2-pro:free` and `fish-audio/s3-pro:free` with the same OpenRouter key, or ElevenLabs when its key is set)
- Keys, models and your favorite game settings are saved once in a config file
- Sound effects, random food and obstacles spawning, and score tracking

## You against the baseline

In a normal game a second board shows the baseline, a path-finding player with no model. It starts with the same obstacles and first fruits and moves at your speed, with its score over its board. When you crash, GAME OVER covers your board and the baseline plays on: Enter starts a new game, Q or Esc quits. The two boards need a terminal of 114 x 26 at the default size, and from 35 rows the scores are drawn big; in a smaller one you play without the baseline.

## Benchmark: two local models

```bash
ollama pull qwen3.5:4b
ollama pull gemma4:e4b
snake-game play --bench
```

Two models play side by side, with a scoreboard between the boards. On macOS `./scripts/setup-mac.sh` installs Ollama and pulls both.

A baseline with no model, `BaselinePlayer`, plays every board too: the shortest safe way to a fruit, otherwise following its own tail. It nearly fills the board, so read it as a ceiling. Its fruits are on the scoreboard and in each summary, and its games in `benchmark/baseline/`. Both start on the same board (same obstacles and first fruits; later fruits are random) once both are loaded, and one stopwatch times both. Each moves as fast as it answers. Nothing helps them: after an unusable answer, or none within 10 seconds, the snake goes straight on. A snake that fails gets red walls and GAME OVER over its board, and waits for the other. A game also ends after as many moves without a fruit as the board has cells.

```bash
snake-game play --bench --games 5 --models qwen3.5:4b,granite4.1:3b
snake-game play --bench --manual     # set the board up by hand first
snake-game play --bench --headless   # no boards, one line per finished game
```

30 games are played unless `--games` says otherwise. Each model's fruits, moves, time, p95 latency, invalid answers and end reason go to `benchmark/<model>/` under the folder you run it from, as a CSV with one row per game and a Markdown summary. Both models must fit in memory together. They share the machine, so compare times only between runs on the same one.

The boards need a terminal of at least 114 x 26 at the default size (`--width 15 --height 15` needs 74 x 21); from 35 rows the scores are drawn big.

LM Studio works too: `snake-game set local-ai-url http://localhost:1234/v1`, then set `local-ai-model` and `local-ai-model-2` to the models you loaded.

## Tech stack

- **Language:** C# (.NET 10); Figgle (the big title and score) and NAudio (voice on Windows only) are the packages in the game itself
- **AI:** [OpenRouter](https://openrouter.ai) API, structured output (default model `google/gemini-2.5-flash-lite`)
- **Voice:** the Windows audio drivers through [NAudio](https://github.com/naudio/NAudio) on Windows (nothing to install), [ffmpeg](https://ffmpeg.org) on macOS and Linux
- **Tests:** xunit

## Project structure

- `SnakeGame.Core`: game rules, settings validation and the OpenRouter and speech clients (the only network access), with no console
- `SnakeGame`: the `snake-game` command-line program: commands, config file, the menu and setup screens, and the terminal game
- `SnakeGame.Tests`: xunit tests for the core, the command line and the eval tooling
- `evals`: scores settings extraction against the real OpenRouter API, both one-shot descriptions and scripted multi-turn setup chats

## Installation

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

On macOS, `./scripts/setup-mac.sh` (run after cloning) installs the SDK, ffmpeg and Ollama if they are missing, and pulls the two benchmark models (several GB), with [Homebrew](https://brew.sh), which it also installs if needed.

```bash
git clone https://github.com/wielkate/SnakeGame.git
cd SnakeGame
dotnet pack SnakeGame --configuration Release --output nupkg
dotnet tool install --global --add-source ./nupkg SnakeGame
snake-game help
```

Without installing: `dotnet run --project SnakeGame -- play`. Tests: `dotnet test`.

Needs a terminal of about 80 x 23 characters or more (more for bigger boards) with colors and emoji.
Sound effects use the system's player: built in on Windows, `afplay` on macOS, `paplay`, `aplay` or `ffplay` on Linux. Without one the game is silent.

## Commands

| Command                         | What it does                                                      |
|---------------------------------|-------------------------------------------------------------------|
| `snake-game play`               | Opens the menu (rain): choose manual, AI by typing or AI by voice |
| `snake-game play --manual`      | Sets the game up by hand, with a board preview                    |
| `snake-game play --ai-typing`   | Sets it up by chatting with the AI                                |
| `snake-game play --ai-voice`    | Sets it up by talking (macOS and Linux need ffmpeg too)           |
| `snake-game set <name> [value]` | Saves a setting in the config file                                |
| `snake-game config [path]`      | Shows every setting, where its value comes from, and the file     |
| `snake-game help [command]`     | Help                                                              |

After the setup a loading screen comes, then the game. Game options without a mode (`snake-game play --obstacles 0`) skip all of that and start the game at once, with your defaults for everything you did not give. In the setups Esc goes on to the next one, also when a mode flag picked the first; Ctrl+C quits.

```bash
snake-game set openrouter-api-key       # asked for, so it stays out of your shell history
snake-game set openrouter-model google/gemini-3.1-flash-lite
snake-game set speed medium             # a default for every game
snake-game play --speed slow --fruits 1 # for this game only
```

### Config file

The first run creates `config.toml` with the defaults, in four parts. Edit it by hand or with `snake-game set`:

```toml
# global game settings
speed = "fast"
snake-color = "green"
board = "dim"
height = 20
width = 25
fruits = 5
obstacles = 5

# API Keys
openrouter-api-key = ""
elevenlabs-api-key = ""

# models
openrouter-model = "google/gemini-2.5-flash-lite"
openrouter-stt-model = "fish-audio/transcribe-2-pro:free"
openrouter-tts-model = "fish-audio/s3-pro:free"
elevenlabs-stt-model = "scribe_v2"
elevenlabs-tts-model = "eleven_flash_v2_5"

# other
elevenlabs-voice = "JBFqnCBsd6RMkjVDRZzb"
microphone = ""
```

Game options for `play` are `--speed`, `--snake-color`, `--board`, `--height`, `--width`, `--fruits`, `--obstacles`. An empty value means not set.

The file is `%APPDATA%\snakegame\config.toml` on Windows and `~/.config/snakegame/config.toml` elsewhere (`snake-game config path` prints it; `SNAKE_CONFIG` moves it). It holds your keys, so on macOS and Linux only you can read it. Environment variables beat the file: `OPENROUTER_API_KEY`, `OPENROUTER_MODEL`, `OPENROUTER_STT_MODEL`, `OPENROUTER_TTS_MODEL`, `ELEVENLABS_API_KEY`, `ELEVENLABS_STT_MODEL`, `ELEVENLABS_TTS_MODEL`, `ELEVENLABS_VOICE_ID`. Every model has a default, so the file always shows what is used; OpenRouter's two speech models are used unless the ElevenLabs key is set.

On Windows voice mode uses the system's own audio, so nothing needs installing. On macOS and Linux the microphone is read through ffmpeg. If it picks the wrong one: `snake-game set microphone <name>` (part of the device name or its number on Windows, a PulseAudio source on Linux, a device index on macOS). If the microphone fails, the chat goes on by typing.

### AI eval results (2026-12-26)

The game's AI setup is a conversation, so a one-shot description does not cover it.
`scripts/chat-evals.cs` compares models the way the game does: the whole chat so far goes to the model on every turn, its answers are kept as it wrote them, and what it heard is merged into the settings.

```powershell
dotnet run --project evals --chat --models google/gemini-3.1-flash-lite --runs 3
```

Each case was asked up to 5 time(s) per model. *Flaky* cases passed some runs and failed others. *Consistency* is the share of answers equal to the most common one. Errors count as failures. Tokens are prompt / output / thinking per request. Cost uses the prices in models.json, thinking counts as output, failed requests are left out.

| Metric                     | google/gemini-3.5-flash-lite | google/gemini-3.1-flash-lite | google/gemini-2.5-flash-lite | nvidia/nemotron-3.5-super-vl:free |
|----------------------------|-----------------------------:|-----------------------------:|-----------------------------:|----------------------------------:|
| Cases                      |                           16 |                           16 |                           15 |                                16 |
| Requests                   |                           80 |                           80 |                     73 of 80 |                                80 |
| Pass rate                  |                          73% |                          74% |                          60% |                               24% |
| Always pass                |                            6 |                            6 |                            6 |                                 0 |
| Flaky                      |                           10 |                           10 |                            6 |                                11 |
| Errors                     |                           19 |                           16 |                           10 |                                37 |
| Consistency                |                          97% |                         100% |                          97% |                               70% |
| Latency p50 / p95          |            3395 ms / 7840 ms |           3166 ms / 21265 ms |            1434 ms / 4457 ms |               25351 ms / 60030 ms |
| Tokens in / out / thinking |                 814 / 85 / 0 |                 834 / 87 / 0 |                 862 / 68 / 0 |                  1015 / 89 / 1271 |
| Cost of the run            |                      $0.0278 |                      $0.0217 |                      $0.0071 |                           $0.0000 |
| Cost per request           |                     $0.00046 |                     $0.00034 |                     $0.00011 |                          $0.00000 |

# Verdict
`google/gemini-3.1-flash-lite` is the best overall pick here leading in pass rate (74%), consistency (100%), and gathering/injection handling at a modest cost—though all models still suffer from heavy flakiness, error rates (16–37), and weak multilingual/memory scores.
`nvidia/nemotron-3.5-super-vl:free` is not viable despite being free, and `google/gemini-2.5-flash-lite` is cut short by a 403 quota/key error.

### Resources

1. [Sounds](https://mixkit.co/free-sound-effects/)
2. [Emoji](https://getemoji.com/)
3. [Square symbols](https://www.i2symbol.com/symbols/square)
