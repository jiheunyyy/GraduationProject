package com.molehunt.voice;

import android.app.Activity;
import android.content.Intent;
import android.media.AudioFormat;
import android.media.AudioRecord;
import android.media.MediaRecorder;
import android.os.Build;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.os.ParcelFileDescriptor;
import android.speech.RecognitionListener;
import android.speech.RecognitionSupport;
import android.speech.RecognitionSupportCallback;
import android.speech.RecognizerIntent;
import android.speech.SpeechRecognizer;
import android.util.Log;
import java.io.OutputStream;
import java.util.ArrayList;
import java.util.concurrent.ConcurrentLinkedQueue;
import java.util.concurrent.atomic.AtomicInteger;
import org.json.JSONObject;

/** On-device ASR with external PCM input (API 33+). Does not mute any audio stream or use a remote recognizer. */
public final class SilentSpeechRecognizer {
    private final Activity activity;
    private final Handler ui = new Handler(Looper.getMainLooper());
    private final AtomicInteger generation = new AtomicInteger();
    private final ConcurrentLinkedQueue<Event> events = new ConcurrentLinkedQueue<>();
    private Session active;
    private int nextSegment;
    private int errors;
    private String language;
    private static final class Event {
        final int generation; final String json;
        Event(int generation, String json) { this.generation = generation; this.json = json; }
    }
    public SilentSpeechRecognizer(Activity activity) { this.activity = activity; }
    public void start(String language) {
        int token = generation.incrementAndGet();
        events.clear();
        ui.post(() -> { closeActive(); this.language = language; errors = 0; open(token); });
    }
    public void stop() {
        generation.incrementAndGet(); events.clear(); ui.post(this::closeActive);
    }
    public String poll() {
        Event event;
        while ((event = events.poll()) != null) if (event.generation == generation.get()) return event.json;
        return null;
    }
    private void emit(int token, String type, String text, int segment) {
        emit(token, type, text, segment, "None");
    }
    private void emit(int token, String type, String text, int segment, String issue) {
        if (token != generation.get()) return;
        try {
            JSONObject object = new JSONObject();
            object.put("type", type); object.put("text", text); object.put("segment", segment); object.put("issue", issue);
            events.add(new Event(token, object.toString()));
            // Recognised speech is never written to the log: a "final" event is logged without its text.
            if (!type.equals("partial")) Log.i("MoleVoice", type + " #" + segment + (type.equals("final") ? "" : " " + text));
        } catch (Exception e) { Log.e("MoleVoice", "event", e); }
    }
    private void closeActive() {
        Session old = active; active = null;
        if (old != null) old.close();
    }
    private void fatal(int token, String reason) { fatal(token, "StartFailed", reason); }
    private void fatal(int token, String issue, String reason) { closeActive(); emit(token, "fatal", reason, 0, issue); }
    private void open(int token) {
        if (token != generation.get()) return;
        if (Build.VERSION.SDK_INT < 33) { fatal(token, "UnsupportedDevice", "알림음 없는 음성 인식은 Android 13 이상이 필요해요"); return; }
        if (!SpeechRecognizer.isOnDeviceRecognitionAvailable(activity)) {
            fatal(token, "ServiceUnavailable", "기기 내 음성 인식 서비스를 사용할 수 없어요"); return;
        }
        try { active = new Session(token); active.prepare(); }
        catch (Exception e) { fatal(token, "음성 인식 준비 실패: " + e); }
    }

    // The recognizer identifies speech. PCM is used only to end its input once that speech falls quiet.
    static final class SpeechEndpoint {
        static final int FRAME_BYTES = 640; // 20 ms, mono PCM16 at 16 kHz
        static final int QUIET_SAMPLES = 8000; // 500 ms
        private double background = 80, peak;
        private int quietSamples;

        boolean observe(byte[] pcm, int count, boolean speech) {
            int samples = count / 2;
            if (samples == 0) return false;
            long energy = 0;
            for (int i = 0; i < samples * 2; i += 2) {
                int value = (pcm[i] & 255) | (pcm[i + 1] << 8);
                energy += (long)value * value;
            }
            double rms = Math.sqrt((double)energy / samples);
            if (!speech) {
                background += (rms - background) * (rms < background ? .15 : .025);
                peak = 0; quietSamples = 0;
                return false;
            }
            peak = Math.max(peak * .99, rms);
            double quietLevel = Math.max(80, Math.max(background * 1.7, peak * .10));
            quietSamples = rms < quietLevel ? quietSamples + samples : 0;
            return quietSamples >= QUIET_SAMPLES;
        }
    }

    private final class Session implements RecognitionListener {
        final int token;
        final SpeechRecognizer recognizer;
        Capture capture;
        int segment = ++nextSegment;
        boolean closed, hadSegments;
        volatile boolean speechInProgress;
        Session(int token) {
            this.token = token;
            recognizer = SpeechRecognizer.createOnDeviceSpeechRecognizer(activity);
            recognizer.setRecognitionListener(this);
        }
        boolean current() { return !closed && active == this && token == generation.get(); }
        void prepare() throws Exception {
            capture = new Capture();
            Intent intent = new Intent(RecognizerIntent.ACTION_RECOGNIZE_SPEECH);
            intent.putExtra(RecognizerIntent.EXTRA_LANGUAGE, language);
            intent.putExtra(RecognizerIntent.EXTRA_LANGUAGE_MODEL, RecognizerIntent.LANGUAGE_MODEL_WEB_SEARCH);
            intent.putExtra(RecognizerIntent.EXTRA_PARTIAL_RESULTS, true);
            intent.putExtra(RecognizerIntent.EXTRA_MAX_RESULTS, 3);
            intent.putExtra(RecognizerIntent.EXTRA_AUDIO_SOURCE, capture.readPipe);
            intent.putExtra(RecognizerIntent.EXTRA_AUDIO_SOURCE_CHANNEL_COUNT, 1);
            intent.putExtra(RecognizerIntent.EXTRA_AUDIO_SOURCE_ENCODING, AudioFormat.ENCODING_PCM_16BIT);
            intent.putExtra(RecognizerIntent.EXTRA_AUDIO_SOURCE_SAMPLING_RATE, 16000);
            intent.putExtra(RecognizerIntent.EXTRA_SEGMENTED_SESSION, RecognizerIntent.EXTRA_AUDIO_SOURCE);
            recognizer.checkRecognitionSupport(intent, activity.getMainExecutor(), new RecognitionSupportCallback() {
                @Override public void onSupportResult(RecognitionSupport support) {
                    if (!current()) return;
                    emit(token, "log", "on-device languages=" + support.getInstalledOnDeviceLanguages(), segment);
                    boolean installed = false;
                    for (String lang : support.getInstalledOnDeviceLanguages())
                        if (lang.equalsIgnoreCase(language) || lang.split("[-_]")[0].equalsIgnoreCase(language.split("[-_]")[0])) installed = true;
                    if (!installed) { fatal(token, "LanguageMissing", "기기 내 한국어 음성 모델이 필요해요. 음성 인식 서비스에서 한국어를 다운로드해 주세요."); return; }
                    try {
                        capture.start(); recognizer.startListening(intent);
                        emit(token, "log", "onDevice=true externalPCM=16000Hz segmented=true (no volume changes)", segment);
                    } catch (Exception e) { fatal(token, "마이크/음성 인식 시작 실패: " + e); }
                }
                @Override public void onError(int error) {
                    if (current()) fatal(token, error == 9 ? "Permission" : error == 12 || error == 13 ? "LanguageMissing" : "StartFailed", "기기 내 음성 인식 지원 확인 실패: " + error);
                }
            });
        }
        void close() {
            closed = true;
            if (capture != null) capture.close();
            try { recognizer.cancel(); } catch (Exception ignored) { }
            recognizer.destroy();
        }
        void finish(int error) {
            if (!current()) return;
            if (error == 9 || error == 12 || error == 13 || error == 14 || error == 15) {
                fatal(token, error == 9 ? "Permission" : error == 12 || error == 13 ? "LanguageMissing" : "StartFailed", "기기 내 음성 인식 오류: " + error); return;
            }
            if (error != 0 && error != 6 && error != 7) errors++;
            if (errors >= 4) { fatal(token, "음성 인식 반복 실패: " + error); return; }
            emit(token, error == 6 || error == 7 ? "miss" : "log", "session ended error=" + error, segment);
            closeActive();
            ui.postDelayed(() -> open(token), error == 0 ? 0 : Math.min(5000, 300 * (1 << errors)));
        }
        String text(Bundle bundle) {
            ArrayList<String> values = bundle == null ? null : bundle.getStringArrayList(SpeechRecognizer.RESULTS_RECOGNITION);
            return values == null ? "" : android.text.TextUtils.join(" | ", values);
        }
        @Override public void onReadyForSpeech(Bundle params) { if (current()) emit(token, "ready", "ready", segment); }
        @Override public void onBeginningOfSpeech() {
            if (current()) { speechInProgress = true; emit(token, "begin", "speech", segment); }
        }
        @Override public void onEndOfSpeech() { if (current()) emit(token, "end", "speech ended", segment); }
        @Override public void onPartialResults(Bundle results) {
            if (!current()) return;
            String heard = text(results);
            if (!heard.isEmpty()) { speechInProgress = true; emit(token, "partial", heard, segment); }
        }
        @Override public void onSegmentResults(Bundle results) {
            if (!current()) return;
            speechInProgress = false;
            errors = 0; hadSegments = true; emit(token, "final", text(results), segment); segment = ++nextSegment;
        }
        @Override public void onResults(Bundle results) {
            if (!current()) return;
            if (!hadSegments) { errors = 0; emit(token, "final", text(results), segment); }
            finish(0);
        }
        @Override public void onEndOfSegmentedSession() { finish(0); }
        @Override public void onError(int error) { finish(error); }
        @Override public void onRmsChanged(float rmsdB) { }
        @Override public void onBufferReceived(byte[] buffer) { }
        @Override public void onEvent(int eventType, Bundle params) { }

        final class Capture {
            final ParcelFileDescriptor readPipe, writePipe;
            final AudioRecord recorder;
            final int bufferSize;
            volatile boolean recording;
            Thread thread;
            Capture() throws Exception {
                ParcelFileDescriptor[] pipe = ParcelFileDescriptor.createPipe();
                readPipe = pipe[0]; writePipe = pipe[1];
                bufferSize = Math.max(3200, AudioRecord.getMinBufferSize(16000, AudioFormat.CHANNEL_IN_MONO, AudioFormat.ENCODING_PCM_16BIT));
                recorder = new AudioRecord(MediaRecorder.AudioSource.VOICE_RECOGNITION, 16000,
                    AudioFormat.CHANNEL_IN_MONO, AudioFormat.ENCODING_PCM_16BIT, bufferSize);
                if (recorder.getState() != AudioRecord.STATE_INITIALIZED) {
                    recorder.release(); readPipe.close(); writePipe.close();
                    throw new IllegalStateException("AudioRecord initialization failed");
                }
            }
            void start() {
                recorder.startRecording(); recording = true;
                thread = new Thread(() -> {
                    try (OutputStream output = new ParcelFileDescriptor.AutoCloseOutputStream(writePipe)) {
                        byte[] buffer = new byte[SpeechEndpoint.FRAME_BYTES];
                        SpeechEndpoint endpoint = new SpeechEndpoint();
                        while (recording) {
                            int count = recorder.read(buffer, 0, buffer.length, AudioRecord.READ_BLOCKING);
                            if (count < 0) throw new IllegalStateException("AudioRecord.read=" + count);
                            if (count <= 0) continue;
                            output.write(buffer, 0, count);
                            if (endpoint.observe(buffer, count, speechInProgress)) {
                                // EOF after the trailing silence flushes Android's segmented external-audio session.
                                Log.i("MoleVoice", "PCM endpoint after 500ms quiet");
                                ui.postDelayed(() -> { if (current()) finish(6); }, 3000);
                                break;
                            }
                        }
                    } catch (Exception e) {
                        if (recording) ui.post(() -> { if (current()) { emit(token, "log", "PCM failed: " + e, segment); finish(3); } });
                    } finally { recorder.release(); }
                }, "MoleVoicePCM");
                thread.start();
            }
            void close() {
                recording = false;
                try { readPipe.close(); } catch (Exception ignored) { }
                try { writePipe.close(); } catch (Exception ignored) { }
                try { recorder.stop(); } catch (Exception ignored) { }
                if (thread == null) recorder.release();
            }
        }
    }
}
