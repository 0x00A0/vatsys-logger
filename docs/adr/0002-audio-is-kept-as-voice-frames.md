# Audio is kept as voice frames and played through the AFV library

The audio of a recording is the Opus voice frames the voice network (AFV) delivered and the ones the recorded controller transmitted, each kept with the time it was seen, the callsign that spoke, its frequencies and the distance ratio of each. The frames go into a file of their own beside the recording. Playback feeds them to an instance of the AFV library's mixing class that the plugin creates for itself, and plays the result through an audio output of its own. The library decodes the frames and adds the radio effects, so playback sounds like vatSys on the live network. Measured on vatSys 0.4.9305: such an instance, fed hand-made frames while vatSys was connected to nothing, gave the noise, the crackle of a weak signal, the blocking tone and the end click.

Received frames are read by a patch that only reads, on the library method that takes every received frame. Transmitted frames come from an internal event of the library. vatSys offers a plugin no public way to either.

## Considered options

- **Record the final mix as sound.** One stream with all effects already in it, about 345 MB an hour as PCM unless it is encoded again. It needs a private field in vatSys's live audio path replaced with a wrapper, it does not hold the recorded controller's own voice, and it cannot tell frequencies or speakers apart. Rejected.
- **Feed vatSys's running AFV client during playback.** Volume, output device and speaker routing would all follow vatSys. It changes the state of the live audio client, needs receivers tuned by selecting radio frequencies, and vatSys rebuilds that state on every connect. Rejected: playback never selects a radio frequency.

## Consequences

- The recording file does not change. A recording can be shared without its audio, and older versions of the plugin still read it.
- Audio is small: only speech is stored, on the order of 10 MB for an hour of continuous speech.
- The adapter references the AFV library and NAudio at compile time, from the vatSys folder. Nothing new is distributed.
- Recording audio needs a patch that is active on a live connection. It reads and nothing else.
- Playback audio follows the AFV settings the library reads for itself. The output device and speaker routing are the plugin's own matter.
- If the library changes shape in a later vatSys, audio turns off and the rest of the plugin keeps working.
