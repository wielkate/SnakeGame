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

In a normal game a second board shows the baseline, a path-finding player with no model. It starts with the same obstacles and first fruits and moves at your speed, with its score over its board. When you crash, GAME OVER covers your board and the baseline plays on: Enter starts a new game, Q or Esc quits.

## Benchmark: two local models

```bash
ollama pull qwen3.5:4b   # 4.0 GB
ollama pull gemma4:e4b   # 6.6 GB
snake-game play --bench
```

Both models are loaded at the same time and answer side by side, sharing the machine, so latency is higher than for a model running alone: on screen, the remaining snake visibly speeds up once the other is out. The difference has not been measured.

A baseline with no model, `BaselinePlayer`, plays every board too: the shortest safe way to a fruit, otherwise following its own tail. Its games in `benchmark/baseline/`. Both start on the same board (same obstacles and first fruits; later fruits are random) once both are loaded. Each moves as fast as it answers.

```bash
snake-game play --bench --games 5 --models qwen3.5:4b,granite4.1:3b
snake-game play --bench --manual     # set the board up by hand first
snake-game play --bench --headless   # no boards, one line per finished game
```

### Experiment: one model, two prompts

`--prompts` gives each side its own prompt, and without `--models` both sides are `local-ai-model`. Neither variant works anything out for the model.

| Prompt    | Difference from the original                                      | Meant to reduce                       |
|-----------|-------------------------------------------------------------------|---------------------------------------|
| `plain`   | none (the prompt of the run below)                                | -                                     |
| `reason`  | writes one short sentence before the move (up to 200 tokens)      | crashes into itself, obstacles, walls |
| `history` | sees its last 12 moves and the moves since it last ate            | games that end as stalled             |

```bash
snake-game play --bench --prompts reason,history --width 15 --height 15 --fruits 5 --obstacles 5
```

Results go to `benchmark/qwen3.5_4b_reason/` and `benchmark/qwen3.5_4b_history/`. Both sides play the same boards. Boards differ between runs, so compare with earlier runs through the baseline's score. Not run with a real model yet.

### Results (2026-12-30)

![snake-llm-benchmark.gif](docs/snake-llm-benchmark.gif)

30 games on a 15x15 board with 5 fruits and 5 obstacles, on macOS 26.4 with 14 logical processors and 48 GB of memory.

| Metric (per game unless noted)   | qwen3.5:4b | gemma4:e4b | Baseline (no model) |
|----------------------------------|-----------:|-----------:|--------------------:|
| Download size                    |     4.0 GB |     6.6 GB |                   - |
| Games won against the other model |        28 |          1 |                   - |
| Fruits, average                  |       13.0 |        2.5 |               168.6 |
| Fruits, median                   |         11 |          2 |                 169 |
| Fruits, best game                |         34 |          7 |                 172 |
| Moves, average                   |        217 |         68 |                   - |
| Time per move, average           |     0.92 s |     1.39 s |              < 1 ms |
| p95 latency, average of games    |     1.65 s |     2.08 s |                   - |
| Invalid answers                  |  0 of 6501 |  0 of 2042 |                   - |
| Ended: wall / self / obstacle    | 1 / 10 / 6 | 25 / 0 / 0 |           0 / 0 / 0 |
| Ended: stalled                   |         13 |          5 |                  30 |

**Verdict:** `qwen3.5:4b` is clearly the better player of the two. It won 28 of 30 games, ate about five times as many fruits, answered faster and is the smaller download. Neither model is close to plain path finding: qwen averages 8% of the baseline's fruits. Every answer was a valid move, so structured output guarantees the format, not a good decision.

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

On macOS, `./scripts/setup-mac.sh` (run after cloning) installs homebrew, the SDK, ffmpeg and Ollama if they are missing, and pulls the two benchmark models.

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

Snake's fixed lines are played from recordings in `SnakeGame/Sounds` (`welcome.mp3`, `menu-retry.mp3` and `voice-mode-start.mp3`), so they cost no text-to-speech credits. They are in the default voice, whichever voice is set. A line whose file is missing is synthesized as usual.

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

The pass rate above counts timeouts and provider errors as failures, so it mixes model quality with availability. Counting only the chats the model answered:

| Model                             | Answered chats passed | Chats lost to timeouts or provider errors |
|-----------------------------------|----------------------:|------------------------------------------:|
| google/gemini-3.5-flash-lite      |       95% (58 of 61) |                                  19 of 80 |
| google/gemini-3.1-flash-lite      |       92% (59 of 64) |                                  16 of 80 |
| google/gemini-2.5-flash-lite      |       64% (44 of 69) |                                   4 of 73 |
| nvidia/nemotron-3.5-super-vl:free |       44% (19 of 43) |                                  37 of 80 |

On answer quality the Gemini 3.1 and 3.5 Flash Lite models are too close to rank on this sample. `google/gemini-3.1-flash-lite` is the pick: it costs less per request ($0.00034 against $0.00046).

### Resources

1. [Sounds](https://mixkit.co/free-sound-effects/)
2. [Emoji](https://getemoji.com/)
3. [Square symbols](https://www.i2symbol.com/symbols/square)
