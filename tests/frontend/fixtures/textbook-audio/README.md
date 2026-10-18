# Synthetic textbook audio

`tone.mp3` is copied without modification from Lexarbor's
`tests/AudioStorageProbe/Fixtures/tone.mp3`. Its source README describes a
generated 440 Hz mono sine wave, 44.1 kHz, 0.5 seconds, encoded with LAME 3.100
at 128 kbit/s. It contains no speech, personal data or third-party audio.
The browser check decodes the bytes with Chromium and plays them with the
native media element; the separate Node lifecycle tests use an Audio substitute.
