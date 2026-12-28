package dev.master202p.pulsedrop;

import android.content.Context;
import android.content.SharedPreferences;
import android.os.Build;
import android.os.Environment;
import android.os.StatFs;
import android.util.DisplayMetrics;

import org.json.JSONArray;
import org.json.JSONObject;

import java.io.BufferedReader;
import java.io.File;
import java.io.FileInputStream;
import java.io.FileOutputStream;
import java.io.InputStreamReader;
import java.io.OutputStream;
import java.net.HttpURLConnection;
import java.net.URL;
import java.security.MessageDigest;
import java.text.SimpleDateFormat;
import java.util.ArrayList;
import java.util.Arrays;
import java.util.Date;
import java.util.List;
import java.util.Locale;
import java.util.TimeZone;
import java.util.UUID;
import java.util.regex.Matcher;
import java.util.regex.Pattern;

/**
 * Pure Java Opt-In anonymous telemetry & action log client (API 24+, zero external libs, no java.util.Base64).
 */
public final class TelemetryClient {
    public static final String ENDPOINT_URL = "https://master202p-telemetry.master202p.workers.dev/v1/event";
    private static final String PREFS = "pulsedrop_prefs";
    private static final int MAX_EVENTS_PER_DAY = 20;
    private static final int MAX_ACTION_LOG = 60;
    private static final int BREADCRUMB_LIMIT = 15;
    private static final int MAX_PENDING = 15;
    private static final int HTTP_TIMEOUT_MS = 4000;

    private static final Pattern RX_USER_WIN = Pattern.compile("(?i)([a-z]:\\\\Users\\\\)[^\\\\/\\r\\n\"']+");
    private static final Pattern RX_USER_POSIX = Pattern.compile("(?i)(/(?:home|users)/)[^/\\r\\n\"']+");
    private static final Pattern RX_URL = Pattern.compile("(?i)\\b(?:https?|ftp)://[^\\s\"'<>]+");
    private static final Pattern RX_EMAIL = Pattern.compile("(?i)\\b[\\w.+-]+@[\\w-]+\\.[\\w.-]+\\b");
    private static final Pattern RX_IPV4 = Pattern.compile("\\b(?:\\d{1,3}\\.){3}\\d{1,3}\\b");
    private static final Pattern RX_SECRET = Pattern.compile("(?i)(token|apikey|api_key|password|secret|cookie|authorization|webhook)\\s*[:=]\\s*[^\\s;,&\"']+");

    private final Context ctx;
    private final SharedPreferences prefs;
    private final String appVersion;
    private final File queueDir;
    private final File actionLogFile;
    private final List<String> actionLog = new ArrayList<String>();
    private final List<String> sentFingerprints = new ArrayList<String>();
    private final long sessionStartMs = System.currentTimeMillis();
    private int sessionActions = 0;
    private int sentToday = 0;
    private String dayKey = "";
    private String lang = "ru";

    public TelemetryClient(Context context, String versionXY) {
        this.ctx = context.getApplicationContext();
        this.prefs = ctx.getSharedPreferences(PREFS, Context.MODE_PRIVATE);
        this.appVersion = normalizeXY(versionXY);
        this.queueDir = new File(ctx.getFilesDir(), "telemetry");
        this.actionLogFile = new File(queueDir, "action-log.jsonl");
        this.lang = prefs.getString("lang", detectSystemLang());
        if (isEnabled()) {
            loadActionLog();
            flushPendingAsync();
        } else {
            clearAllLocal();
        }
    }

    public static String detectSystemLang() {
        try {
            String l = Locale.getDefault().getLanguage();
            return "ru".equalsIgnoreCase(l) ? "ru" : "en";
        } catch (Throwable t) {
            return "en";
        }
    }

    public synchronized boolean isEnabled() {
        return prefs.getBoolean("telemetryEnabled", false);
    }

    public synchronized boolean isPromptShown() {
        return prefs.getBoolean("telemetryPromptShown", false);
    }

    public synchronized String getInstallId() {
        String id = prefs.getString("installId", "");
        if (id == null || id.length() == 0) {
            id = UUID.randomUUID().toString().replace("-", "");
            prefs.edit().putString("installId", id).apply();
        }
        return id;
    }

    public synchronized void setLang(String newLang) {
        this.lang = "en".equalsIgnoreCase(newLang) ? "en" : "ru";
    }

    public synchronized void setOptIn(boolean enabled, boolean markPromptShown) {
        SharedPreferences.Editor ed = prefs.edit().putBoolean("telemetryEnabled", enabled);
        if (markPromptShown) ed.putBoolean("telemetryPromptShown", true);
        if (!enabled) {
            ed.putString("installId", UUID.randomUUID().toString().replace("-", ""));
            actionLog.clear();
            sessionActions = 0;
        }
        ed.apply();
        if (!enabled) clearAllLocal();
    }

    public static String scrub(String input, int maxLen) {
        if (input == null || input.length() == 0) return "";
        String s = input;
        s = RX_URL.matcher(s).replaceAll("<URL>");
        s = RX_EMAIL.matcher(s).replaceAll("<EMAIL>");
        s = RX_SECRET.matcher(s).replaceAll("$1=<REDACTED>");
        s = RX_USER_WIN.matcher(s).replaceAll("$1<USER>");
        s = RX_USER_POSIX.matcher(s).replaceAll("$1<USER>");
        s = RX_IPV4.matcher(s).replaceAll("<IP>");
        if (maxLen > 0 && s.length() > maxLen) s = s.substring(0, maxLen) + "...";
        return s;
    }

    public synchronized void recordAction(String action, boolean ok, long ms, String detail) {
        String cleanAct = scrub(action == null ? "-" : action, 36).replace('|', '/');
        String cleanDet = scrub(detail == null ? "" : detail, 80).replace('|', '/');
        String line = utcTimeShort() + "Z | " + cleanAct + " | " + (ok ? "OK" : "FAIL") + " | " + Math.max(0, ms) + "ms";
        if (cleanDet.length() > 0) line = line + " | " + cleanDet;

        sessionActions++;
        actionLog.add(line);
        while (actionLog.size() > MAX_ACTION_LOG) actionLog.remove(0);

        if (isEnabled()) {
            try {
                if (!queueDir.exists()) queueDir.mkdirs();
                FileOutputStream fos = new FileOutputStream(actionLogFile, true);
                fos.write((line + "\n").getBytes("UTF-8"));
                fos.close();
            } catch (Throwable ignored) {}
        }
    }

    public synchronized JSONArray getActionLogArray(int maxLines) {
        JSONArray arr = new JSONArray();
        int start = maxLines > 0 && actionLog.size() > maxLines ? actionLog.size() - maxLines : 0;
        for (int i = start; i < actionLog.size(); i++) arr.put(actionLog.get(i));
        return arr;
    }

    public String buildEventJson(String eventType, String action, Throwable ex, long durationMs, boolean ok, JSONObject extraTools) {
        try {
            JSONObject d = new JSONObject();
            d.put("app", "PulseDrop");
            d.put("version", appVersion);
            d.put("event", eventType == null || eventType.length() == 0 ? "op" : eventType);
            d.put("ts_utc", utcIso());
            d.put("install_id", getInstallId());
            d.put("os_ver", "Android " + Build.VERSION.RELEASE);
            d.put("arch", Build.SUPPORTED_ABIS != null && Build.SUPPORTED_ABIS.length > 0 && Build.SUPPORTED_ABIS[0].contains("64") ? "x64" : "x86");
            d.put("dotnet", "API-" + Build.VERSION.SDK_INT);
            d.put("lang", lang);
            d.put("action", scrub(action == null ? "" : action, 64));
            d.put("duration_ms", Math.max(0, durationMs));
            d.put("ok", ok);
            d.put("mem_mb", getMemMb());
            d.put("free_disk_gb", getFreeDiskGb());

            JSONObject tools = new JSONObject();
            tools.put("platform", "android-webview");
            tools.put("device", primaryAbi() + " / API-" + Build.VERSION.SDK_INT);
            tools.put("screen", getScreenDp());
            boolean canInst = Build.VERSION.SDK_INT < 26 || ctx.getPackageManager().canRequestPackageInstalls();
            tools.put("can_install", canInst ? "yes" : "no");
            tools.put("session", getSessionLabel());
            if (extraTools != null) {
                JSONArray names = extraTools.names();
                if (names != null) {
                    for (int i = 0; i < names.length() && tools.length() < 16; i++) {
                        String k = scrub(names.optString(i, ""), 28);
                        String v = scrub(extraTools.optString(k, ""), 48);
                        if (k.length() > 0) tools.put(k, v);
                    }
                }
            }
            d.put("tools", tools);

            if ("log".equals(eventType)) {
                d.put("action_log", getActionLogArray(MAX_ACTION_LOG));
            } else if ("op".equals(eventType) || "error".equals(eventType) || "crash".equals(eventType)) {
                d.put("action_log", getActionLogArray(BREADCRUMB_LIMIT));
            }

            if (ex != null) {
                String excType = ex.getClass().getName();
                String msg = scrub(ex.getMessage() == null ? "" : ex.getMessage(), 400);
                String stack = scrub(stackToString(ex), 2000);
                d.put("exc_type", excType);
                d.put("message", msg);
                d.put("stack", stack);
                d.put("fingerprint", sha256Short("PulseDrop|" + appVersion + "|" + excType + "|" + topFrame(stack)));
            }
            return d.toString();
        } catch (Throwable t) {
            return "{}";
        }
    }

    public void trackEventAsync(final String eventType, final String action, final Throwable ex, final long durationMs, final boolean ok, final JSONObject extraTools) {
        if (!isEnabled()) return;
        String fp = "";
        if (ex != null) {
            String stack = scrub(stackToString(ex), 2000);
            fp = sha256Short("PulseDrop|" + appVersion + "|" + ex.getClass().getName() + "|" + topFrame(stack));
        }
        if (!reserveQuota(fp)) return;
        final String json = buildEventJson(eventType, action, ex, durationMs, ok, extraTools);
        new Thread(new Runnable() {
            @Override public void run() {
                if (!tryPostJson(json)) savePending(json);
            }
        }).start();
    }

    public void saveCrashSync(String action, Throwable ex) {
        recordAction("crash:" + action, false, 0, ex != null ? ex.getClass().getSimpleName() : "");
        if (!isEnabled()) return;
        String json = buildEventJson("crash", action, ex, 0, false, null);
        savePending(json);
    }

    public void saveSessionSummarySync() {
        if (!isEnabled()) return;
        synchronized (this) {
            if (sessionActions < 2) return;
        }
        String json = buildEventJson("log", "session_summary", null, 0, true, null);
        savePending(json);
    }

    public boolean sendLogsNow(String action) {
        recordAction("send_logs", true, 0, "manual");
        String json = buildEventJson("log", action == null ? "manual_send_logs" : action, null, 0, true, null);
        return tryPostJson(json);
    }

    public void flushPendingAsync() {
        if (!isEnabled()) return;
        new Thread(new Runnable() {
            @Override public void run() {
                try {
                    if (!queueDir.exists()) return;
                    File[] files = queueDir.listFiles();
                    if (files == null) return;
                    Arrays.sort(files);
                    for (File f : files) {
                        if (!isEnabled()) break;
                        String n = f.getName();
                        if (!n.startsWith("pending-") || !n.endsWith(".json")) continue;
                        String body = readUtf8(f);
                        if (tryPostJson(body)) {
                            try { f.delete(); } catch (Throwable ignored) {}
                        } else {
                            break;
                        }
                    }
                } catch (Throwable ignored) {}
            }
        }).start();
    }

    private synchronized boolean reserveQuota(String fp) {
        String today = utcDate();
        if (!today.equals(dayKey)) {
            dayKey = today;
            sentToday = 0;
            sentFingerprints.clear();
        }
        if (sentToday >= MAX_EVENTS_PER_DAY) return false;
        if (fp != null && fp.length() > 0 && sentFingerprints.contains(fp)) return false;
        sentToday++;
        if (fp != null && fp.length() > 0) sentFingerprints.add(fp);
        return true;
    }

    private boolean tryPostJson(String json) {
        if (json == null || json.length() == 0) return false;
        HttpURLConnection conn = null;
        try {
            byte[] data = json.getBytes("UTF-8");
            if (data.length > 16000) return false;
            URL url = new URL(ENDPOINT_URL);
            conn = (HttpURLConnection) url.openConnection();
            conn.setRequestMethod("POST");
            conn.setConnectTimeout(HTTP_TIMEOUT_MS);
            conn.setReadTimeout(HTTP_TIMEOUT_MS);
            conn.setDoOutput(true);
            conn.setRequestProperty("Content-Type", "application/json; charset=utf-8");
            conn.setRequestProperty("User-Agent", "PulseDrop-Android/" + appVersion);
            OutputStream os = conn.getOutputStream();
            os.write(data);
            os.flush();
            os.close();
            int code = conn.getResponseCode();
            return code >= 200 && code < 300;
        } catch (Throwable t) {
            return false;
        } finally {
            if (conn != null) conn.disconnect();
        }
    }

    private void savePending(String json) {
        try {
            if (!queueDir.exists()) queueDir.mkdirs();
            File[] existing = queueDir.listFiles();
            if (existing != null && existing.length >= MAX_PENDING) {
                Arrays.sort(existing);
                for (File f : existing) {
                    if (f.getName().startsWith("pending-")) {
                        try { f.delete(); } catch (Throwable ignored) {}
                        break;
                    }
                }
            }
            File out = new File(queueDir, "pending-" + System.currentTimeMillis() + ".json");
            FileOutputStream fos = new FileOutputStream(out);
            fos.write(json.getBytes("UTF-8"));
            fos.close();
        } catch (Throwable ignored) {}
    }

    private void loadActionLog() {
        try {
            if (!actionLogFile.exists()) return;
            BufferedReader br = new BufferedReader(new InputStreamReader(new FileInputStream(actionLogFile), "UTF-8"));
            List<String> tmp = new ArrayList<String>();
            String line;
            while ((line = br.readLine()) != null) {
                String tr = line.trim();
                if (tr.length() > 0) tmp.add(tr);
            }
            br.close();
            synchronized (this) {
                actionLog.clear();
                int start = Math.max(0, tmp.size() - MAX_ACTION_LOG);
                for (int i = start; i < tmp.size(); i++) actionLog.add(tmp.get(i));
            }
        } catch (Throwable ignored) {}
    }

    private void clearAllLocal() {
        try {
            if (!queueDir.exists()) return;
            File[] files = queueDir.listFiles();
            if (files != null) {
                for (File f : files) {
                    try { f.delete(); } catch (Throwable ignored) {}
                }
            }
        } catch (Throwable ignored) {}
    }

    private String getSessionLabel() {
        long sec = Math.max(0, (System.currentTimeMillis() - sessionStartMs) / 1000L);
        String dur = sec >= 60 ? ((sec / 60) + "m" + String.format(Locale.US, "%02d", sec % 60) + "s") : (sec + "s");
        return dur + " / " + sessionActions + " acts";
    }

    private String primaryAbi() {
        return (Build.SUPPORTED_ABIS != null && Build.SUPPORTED_ABIS.length > 0) ? Build.SUPPORTED_ABIS[0] : "arm";
    }

    private String getScreenDp() {
        try {
            DisplayMetrics dm = ctx.getResources().getDisplayMetrics();
            int w = Math.round(dm.widthPixels / Math.max(0.5f, dm.density));
            int h = Math.round(dm.heightPixels / Math.max(0.5f, dm.density));
            return w + "x" + h + "dp";
        } catch (Throwable t) { return "?"; }
    }

    private int getMemMb() {
        try {
            Runtime rt = Runtime.getRuntime();
            return (int) ((rt.totalMemory() - rt.freeMemory()) / (1024L * 1024L));
        } catch (Throwable t) { return 0; }
    }

    private int getFreeDiskGb() {
        try {
            StatFs sf = new StatFs(ctx.getFilesDir().getAbsolutePath());
            long avail = Build.VERSION.SDK_INT >= 18 ? sf.getAvailableBytes() : ((long) sf.getAvailableBlocks() * (long) sf.getBlockSize());
            return (int) (avail / (1024L * 1024L * 1024L));
        } catch (Throwable t) { return -1; }
    }

    private static String normalizeXY(String v) {
        if (v == null) return "1.4";
        String clean = v.trim();
        if (clean.startsWith("v") || clean.startsWith("V")) clean = clean.substring(1);
        String[] parts = clean.split("\\.");
        return parts.length >= 2 ? (parts[0] + "." + parts[1]) : "1.4";
    }

    private static String readUtf8(File f) throws Exception {
        BufferedReader br = new BufferedReader(new InputStreamReader(new FileInputStream(f), "UTF-8"));
        StringBuilder sb = new StringBuilder();
        String line;
        while ((line = br.readLine()) != null) sb.append(line);
        br.close();
        return sb.toString();
    }

    private static String stackToString(Throwable ex) {
        StringBuilder sb = new StringBuilder();
        sb.append(ex.getClass().getName()).append(": ").append(ex.getMessage() == null ? "" : ex.getMessage()).append('\n');
        StackTraceElement[] els = ex.getStackTrace();
        for (int i = 0; i < els.length && i < 20; i++) {
            sb.append("  at ").append(els[i].toString()).append('\n');
        }
        return sb.toString();
    }

    private static String topFrame(String stack) {
        if (stack == null) return "";
        String[] lines = stack.split("[\\r\\n]+");
        return lines.length > 1 ? lines[1].trim() : (lines.length > 0 ? lines[0].trim() : "");
    }

    private static String sha256Short(String raw) {
        try {
            MessageDigest md = MessageDigest.getInstance("SHA-256");
            byte[] b = md.digest(raw.getBytes("UTF-8"));
            StringBuilder sb = new StringBuilder(16);
            for (int i = 0; i < 8; i++) sb.append(String.format(Locale.US, "%02x", b[i] & 0xFF));
            return sb.toString();
        } catch (Throwable t) {
            return "0000000000000000";
        }
    }

    private static String utcIso() {
        SimpleDateFormat f = new SimpleDateFormat("yyyy-MM-dd'T'HH:mm:ss'Z'", Locale.US);
        f.setTimeZone(TimeZone.getTimeZone("UTC"));
        return f.format(new Date());
    }

    private static String utcTimeShort() {
        SimpleDateFormat f = new SimpleDateFormat("HH:mm:ss", Locale.US);
        f.setTimeZone(TimeZone.getTimeZone("UTC"));
        return f.format(new Date());
    }

    private static String utcDate() {
        SimpleDateFormat f = new SimpleDateFormat("yyyy-MM-dd", Locale.US);
        f.setTimeZone(TimeZone.getTimeZone("UTC"));
        return f.format(new Date());
    }
}
