package com.molehunt.voice;

/** Exercises the PCM endpoint on the host JVM using the Android plugin's actual implementation. */
public final class VerifySpeechEndpoint {
    static byte[] frame(int amplitude) {
        byte[] bytes = new byte[SilentSpeechRecognizer.SpeechEndpoint.FRAME_BYTES];
        for (int i = 0; i < bytes.length; i += 2) {
            int sample = (i % 4 == 0) ? amplitude : -amplitude;
            bytes[i] = (byte)sample;
            bytes[i + 1] = (byte)(sample >> 8);
        }
        return bytes;
    }

    static void expect(SilentSpeechRecognizer.SpeechEndpoint endpoint, byte[] frame, boolean speaking, int frames, boolean lastEnds) {
        for (int i = 1; i <= frames; i++) {
            if (endpoint.observe(frame, frame.length, speaking) != (lastEnds && i == frames))
                throw new AssertionError("Unexpected endpoint on frame " + i);
        }
    }

    public static void main(String[] args) {
        var endpoint = new SilentSpeechRecognizer.SpeechEndpoint();
        byte[] room = frame(30), voice = frame(2500);
        expect(endpoint, room, false, 100, false); // listening in silence
        expect(endpoint, voice, true, 5, false);   // a single short syllable
        expect(endpoint, room, true, 25, true);
        expect(endpoint, room, false, 1, false);   // next native segment
        expect(endpoint, voice, true, 20, false);
        expect(endpoint, room, true, 18, false);   // pause inside a multiword spell
        expect(endpoint, voice, true, 10, false);
        expect(endpoint, room, true, 25, true);
        byte[] noise = frame(320);
        expect(endpoint, noise, false, 150, false);
        expect(endpoint, voice, true, 10, false);
        expect(endpoint, noise, true, 25, true);
        System.out.println("Passed: idle, short spell, within-phrase pause, noisy room");
    }
}
