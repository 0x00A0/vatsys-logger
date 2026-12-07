# Playback logs in as the recorded controller

During playback vatSys connects to the playback server with the recorded controller's own callsign, so the picture reads "I control this aircraft" as it did at the time. vatSys only moves an FDR it owns through activation and acceptance when the local controller acts, and a packet that comes back from its own callsign does not do that (measured on vatSys 0.4.9305: the aircraft became tracked by me but stayed PREACTIVE). So the plugin repeats a small set of the recorded controller's operations through the public vatSys API, and feeds every other packet unchanged.

## Considered options

- **Log in under a different callsign and only feed packets.** No API calls and every packet is one to one, but the recorded controller's aircraft show as another controller's. Rejected: the recording would no longer show the session from the recorded controller's seat.

## Consequences

- Each repeated operation needs a rule from recorded packet to vatSys API call. Recordings come from vatSys only, so there is one set of rules.
- vatSys acts as a controller on duty during playback: it sends its own estimates and may assign its own SSR codes, so the picture can differ from the recording in those details.
