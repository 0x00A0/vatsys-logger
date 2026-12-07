# vatSys Logger

A vatSys plugin that keeps what a controller's client exchanged with the network and shows it again later inside vatSys.

## Language

**Packet**:
One line of FSD traffic, in the form the network carries it.
_Avoid_: message, PDU, frame

**Recording**:
The packets one client sent and received during one network connection, in order, each with the time it was seen.
_Avoid_: log, capture, dump

**Recorded controller**:
The controller whose connection produced a recording.
_Avoid_: owner, logger, source

**Playback**:
Showing a recording again inside vatSys at its original pace, as the recorded controller saw it.
_Avoid_: replay, simulation

**Playback server**:
The server a controller selects in vatSys to watch a playback instead of connecting to the live network.
_Avoid_: LocalHost, mock server, local server

**Repeated operation**:
Something the recorded controller did to an aircraft that playback performs again inside vatSys, because feeding the packet back is not enough to show it.
_Avoid_: action replay, injected command
