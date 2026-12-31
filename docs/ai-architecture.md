# AI architecture

This document explains how the AI parts of SnakeGame work

## 1. Components

![Components](ai-components.png)

The diagram shows only the main path. Helpers such as `SettingsDraft`, `ChatReply`, `SpeechDetector` and `SetupAnswers` are in the table below.

Everything that can be tested without a console, a microphone or a network is in `SnakeGame.Core`.

| Piece                                                | Where | Job                                                                                                                                    |
|------------------------------------------------------|-------|----------------------------------------------------------------------------------------------------------------------------------------|
| `SettingsDraft`                                      | Core  | 6 topics (speed, snake color, board style, fruits, board size, obstacles).                                                             |
| `OpenRouterClient`                                   | Core  | Builds the prompt and the JSON schema, posts to OpenRouter, retries, and reads the answer.                                             |
| `ChatReply`                                          | Core  | Parses the model's JSON and rescues settings that leaked into the text.                                                                |
| `ISpeechService`                                     | Core  | `TranscribeAsync` (PCM in, text out) and `SpeakAsync` (text in, MP3 out). `OpenRouterAudioClient` and `ElevenLabsClient` implement it. |
| `SpeechDetector`                                     | Core  | Decides from the microphone level when the player is talking.                                                                          |
| `SetupAnswers`                                       | Core  | Maps the spoken menu answer ("manually", "AI by typing", "AI by voice") to a mode.                                                     |
| `ChatSession`                                        | App   | Holds the history and the draft,                                                                                                       |
| `Services`                                           | App   | Finds keys and models (environment variable, then config file) and picks the speech provider: ElevenLabs or OpenRouter.                |
| `Voice`                                              | App   | Microphone capture and MP3 playback (NAudio on Windows, ffmpeg elsewhere).                                                             |
| `Screens` (`ChatbotTab`, `VoiceScreen`, `MenuVoice`) | App   | Draw, read keys and run the turns. No AI logic.                                                                                        |

## 2. One turn of the setup chat

![One chat turn](ai-chat-turn.png)

The text chat and the voice chat run the same turn. The voice chat only adds transcription before it and speech after it.

How the design keeps the model honest:

- **The schema and the prompt come from the same ranges.** The JSON schema and the written limits are built from `GameSettings.HeightRange` and friends, so the model cannot be told something the game rejects.
- **Instructions and player text travel apart.** Rules go in the system message, the player's words in user messages, and a message is cut to 300 characters. This lowers the risk of prompt injection but does not prevent it: the model still reads the player's words. The schema and the clamping limit what a successful injection could change.
  
## 3. The voice loop

![Voice loop](ai-voice-loop.png)

The microphone is always open on the voice screen. There is no push-to-talk.

## 4. How it is tested

- Core clients are tested with a fake HTTP handler: retries, error messages, parsing, odd answers.
- `ChatSession`, `SettingsDraft`, `ChatReply`, `SetupAnswers` and `SpeechDetector` are plain unit tests.
- The `evals` project runs real models: one-shot descriptions and scripted multi-turn chats, repeated several times, so flaky cases show up.

## 5. What an agent version would look like

![Agent alternative](ai-agent-alternative.png)

In an agent design the model does not return settings in JSON. It calls functions the game exposes, and the game answers each call:

| Tool                                                                                               | What the game does                                                                                        |
|----------------------------------------------------------------------------------------------------|-----------------------------------------------------------------------------------------------------------|
| `set_speed`, `set_fruits`, `set_obstacles`, `set_snake_color`, `set_board_style`, `set_board_size` | Validates, clamps, updates `SettingsDraft`, and returns the value actually stored and what is still open. |
| `start_game`                                                                                       | Refuses with the open topics when the draft is not complete.                                              |
| `choose_setup`                                                                                     | Replaces `SetupAnswers` in the menu.                                                                      |
| `play_again`, `quit`                                                                               | Voice control after a round.                                                                              |

A turn becomes a loop: send history and tool definitions, run the tool calls the model returns, send the results back, and repeat until the model answers in plain text. 

- This project doesn't use agent because there is **nothing to plan** and **latency matters**. A tool loop needs at least one more model call per turn to produce the spoken reply from the tool results, so the Thinking state gets longer on every turn. 
- Agent will pay off as AI gets more to do than setup: voice commands during or after a round, adaptive difficulty, a coach that reads a game log.

## Regenerating the diagrams

```bash
dot -Tpng -Gdpi=130 docs/diagrams/ai-components.dot -o docs/ai-components.png
dot -Tpng -Gdpi=160 docs/diagrams/ai-agent-alternative.dot -o docs/ai-agent-alternative.png
mmdc -i docs/diagrams/ai-chat-turn.mmd -o docs/ai-chat-turn.png -s 2 -b white -w 1100
mmdc -i docs/diagrams/ai-voice-loop.mmd -o docs/ai-voice-loop.png -s 2 -b white
```
