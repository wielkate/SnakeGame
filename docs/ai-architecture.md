# AI architecture: chat and voice

This document explains how the AI parts of SnakeGame work: the setup chat (typed or spoken) and the voice around it. It does not cover the game itself. It also describes what an agent-style design would look like here, and why the project does not use one.

The AI never plays or changes the game. Its only job is to turn what the player says into six settings, then the game starts.

## 1. Pieces and boundaries

![Components](ai-components.png)

The diagram shows only the main path. Helpers such as `SettingsDraft`, `ChatReply`, `SpeechDetector` and `SetupAnswers` are in the table below.

The split follows one rule: **everything that can be tested without a console, a microphone or a network is in `SnakeGame.Core`**.

| Piece | Where | Job |
|---|---|---|
| `SettingsDraft` | Core | The six topics (speed, snake color, board style, fruits, board size, obstacles). Null means still open. `Merge` keeps what is settled, `Describe()` says it in words for the model, `ToSettings()` fills the rest with defaults and clamps. |
| `OpenRouterClient` | Core | Builds the prompt and the JSON schema, posts to OpenRouter, retries, and reads the answer. |
| `ChatReply` | Core | Parses the model's JSON, removes control characters (the reply is printed and spoken), and rescues settings that leaked into the text. |
| `ISpeechService` | Core | Two methods: `TranscribeAsync` (PCM in, text out) and `SpeakAsync` (text in, MP3 out). `OpenRouterAudioClient` and `ElevenLabsClient` implement it. |
| `SpeechDetector` | Core | Decides from the microphone level when the player started and stopped talking. It is fed a level and a clock, so it is a plain unit test. |
| `SetupAnswers` | Core | Maps the spoken menu answer ("manually", "AI by typing", "AI by voice") to a mode with regular expressions. |
| `ChatSession` | App | Holds the history and the draft, trims messages, and does not let the model claim the game is ready too early. Used by both the text and the voice chat. |
| `Services` | App | Finds keys and models (environment variable, then config file) and picks the speech provider: ElevenLabs when its key is set, otherwise OpenRouter. |
| `Voice` | App | Microphone capture and MP3 playback (NAudio on Windows, ffmpeg elsewhere). |
| `ChatbotTab`, `VoiceScreen`, `MenuVoice` | App | The screens. They draw, read keys and run the turns. They hold no AI logic. |

Network access is only in the Core clients, so a fake `HttpMessageHandler` is enough to test them offline.

## 2. One turn of the setup chat

![One chat turn](ai-chat-turn.png)

The text chat and the voice chat run the same turn. The voice chat only adds transcription before it and speech after it.

How the design keeps the model honest:

- **The game is the source of truth, not the chat history.** Each turn the system prompt carries `SettingsDraft.Describe()`: "Settled so far: ... Still open: ...". The model is told what is set instead of being left to remember it.
- **The schema and the prompt come from the same ranges.** The JSON schema and the written limits are built from `GameSettings.HeightRange` and friends, so the model cannot be told something the game rejects. `Normalize()` still clamps whatever comes back.
- **Instructions and player text travel apart.** Rules go in the system message, the player's words in user messages, and a message is cut to 300 characters. This is the project's answer to prompt injection.
- **Failures are values.** `ChatSession.AskAsync` returns a `Turn` with a reply or an error, forgets the failed message so the player can say it again, and lets cancellation through. A failed AI turn never ends the game: the player can type, or use the manual setup.
- **Transient errors are retried.** Timeouts, dropped connections, 408, 429 and 5xx are retried (three attempts by default); a bad key or a bad request fails at once with the provider's message.
- **Two small guards cover known model habits.**
  - `ChatReply.Unwrap` finds settings written into the reply text, such as "(fruitsNumber: 9)", uses them for empty fields and cuts them out of the text.
  - `ChatSession` replaces a "ready" or "all set" reply with the list of open topics while the draft is not complete.

Six topics, seven fields: the model's JSON has seven setting fields (`speed`, `snakeColor`, `boardColor`, `boardHeight`, `boardWidth`, `fruitsNumber`, `obstaclesNumber`), but board size is one topic made of two fields, height and width. A topic counts as settled when either of them is set; the other falls back to the default.

The game starts by itself when `SettledCount == 6`. The model never starts it.

## 3. The voice loop

![Voice loop](ai-voice-loop.png)

The microphone is always open on the voice screen. There is no push-to-talk.

- **Finding speech.** `SpeechDetector` reports `Started` when the level goes over a threshold and `Ended` after one second of silence. The audio kept for the turn starts 0.4 s before the first loud moment, so the first word is not cut off. Anything shorter than 0.3 s (a click, a cough) is ignored.
- **One turn at a time.** After `Ended` the screen moves to Thinking: transcribe, ask the AI (section 2), read the answer aloud. The microphone keeps recording during Speaking, so when playback ends the buffer is dropped: it holds Snake's own voice.
- **Silence before every answer.** A lead-in of silence (`LeadInMilliseconds`, 1200) is put before each spoken answer, because the start of read-aloud audio was being clipped.
- **Providers.** The same `ISpeechService` calls go to OpenRouter's audio models or to ElevenLabs, whichever `Services` picks. Voice needs no key beyond the OpenRouter one.
- **Falling back.** If the microphone cannot start, the chat continues by typing and says why. A failed transcription shows the reason and waits for the player to speak again.
- **Menu voice is a separate, smaller flow.** After the intro sound, `MenuVoice` asks "manually, with AI by typing, or with AI by voice?" and listens for up to 12 seconds, up to three rounds. The answer goes through `SetupAnswers.Parse`, which is regular expressions, not a model call. Any key cancels it, and without a key or a microphone it stays silent, so the keyboard always works.

## 4. How it is tested

- Core clients are tested with a fake HTTP handler: retries, error messages, parsing, odd answers.
- `ChatSession`, `SettingsDraft`, `ChatReply`, `SetupAnswers` and `SpeechDetector` are plain unit tests.
- The `evals` project runs real models: one-shot descriptions and scripted multi-turn chats (`evals/Chat/chat-cases.json`: changed minds, small talk, settings the player never asked for), repeated several times, so flaky cases show up. The same cases run per model, which is how models are compared.

## 5. What an agent version would look like

![Agent alternative](ai-agent-alternative.png)

In an agent design the model does not return settings in JSON. It calls functions the game exposes, and the game answers each call:

| Tool | What the game does |
|---|---|
| `set_speed`, `set_fruits`, `set_obstacles`, `set_snake_color`, `set_board_style`, `set_board_size` | Validates, clamps, updates `SettingsDraft`, and returns the value actually stored and what is still open. |
| `start_game` | Refuses with the open topics when the draft is not complete. |
| `choose_setup` | Replaces `SetupAnswers` in the menu. |
| `play_again`, `quit` | Voice control after a round. |

A turn becomes a loop: send history and tool definitions, run the tool calls the model returns, send the results back, and repeat until the model answers in plain text. `Unwrap` and the "ready" guard would no longer be needed, because settings only travel as arguments and `start_game` is the authority.

## 6. Why this project does not use one

The agent design is real and well suited to bigger problems. For this app it costs more than it gives.

1. **The decision space is a form.** Six enumerated topics and one action. A single structured answer per turn already covers it, and the game already tells the model what is settled. There is nothing to plan and no step depends on a tool's result in a way the draft does not already handle.
2. **Latency matters most in voice.** Each turn already pays for transcription and speech. A tool loop needs at least one more model call per turn to produce the spoken reply from the tool results, so the Thinking state gets longer on every turn.
3. **Tool calling is less uniform than JSON schema output.** The default model is a small, cheap one, and the project compares models and supports free ones. Tool support and reliability differ across them, so every model would have to be checked again in the evals.
4. **More moving parts for the same result.** A loop needs an iteration cap, a tool executor, error handling for malformed arguments and a larger eval surface. What it removes is about two small, tested guards.
5. **The menu does not need a model.** Three spoken options matched by regular expressions are instant, free and deterministic, and the tests are one line per phrase.
6. **Bounded behavior is a feature.** One model call per turn has a known cost and a known worst case.

### What would change the answer

- The AI gets more to do than setup: voice commands during or after a round, adaptive difficulty, a coach that reads a game log. Then several actions and several screens share one conversation, and tools pay off.
- The guards keep growing. A third or fourth patch for a new model habit is the signal that the free-form JSON approach has run out.
- The models the project targets get reliable, fast tool calling, so the extra round trip stops mattering.

### Cheaper steps that stay inside the current design

- Keep the one-call-per-turn JSON design and add fields to the schema instead of tools (for example an explicit "wants to start" flag), so the game still decides.
- If the menu answer ever needs to be more flexible than the regular expressions, classify it with the same JSON-schema call into the `SetupAnswer` enum, not with a loop.
- Add eval cases for each new behavior first. They are what shows when the current design is failing.

## Regenerating the diagrams

The sources are in `docs/diagrams/`: Graphviz (`.dot`) for the component and agent diagrams, Mermaid (`.mmd`) for the sequence and state diagrams.

```bash
dot -Tpng -Gdpi=130 docs/diagrams/ai-components.dot -o docs/ai-components.png
dot -Tpng -Gdpi=160 docs/diagrams/ai-agent-alternative.dot -o docs/ai-agent-alternative.png
mmdc -i docs/diagrams/ai-chat-turn.mmd -o docs/ai-chat-turn.png -s 2 -b white -w 1100
mmdc -i docs/diagrams/ai-voice-loop.mmd -o docs/ai-voice-loop.png -s 2 -b white
```
