package dev.master202p.pulsedrop;

import android.app.Activity;
import android.app.DownloadManager;
import android.content.ClipData;
import android.content.ClipboardManager;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;
import android.content.pm.PackageInfo;
import android.graphics.Color;
import android.net.Uri;
import android.os.Build;
import android.os.Bundle;
import android.os.Environment;
import android.view.View;
import android.webkit.JavascriptInterface;
import android.webkit.WebChromeClient;
import android.webkit.WebResourceRequest;
import android.webkit.WebResourceResponse;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import android.widget.Toast;

import org.json.JSONArray;
import org.json.JSONObject;

import java.io.BufferedReader;
import java.io.ByteArrayInputStream;
import java.io.InputStream;
import java.io.InputStreamReader;
import java.net.HttpURLConnection;
import java.net.URL;
import java.net.URLEncoder;
import java.util.Locale;
import java.util.regex.Matcher;
import java.util.regex.Pattern;

public class MainActivity extends Activity {
    private static final String VIRTUAL_HOST = "app.pulsedrop.local";
    private static final String START_URL = "https://" + VIRTUAL_HOST + "/index.html";
    private static final String MANIFEST_URL = "https://master202p-dev.github.io/PulseDrop/manifest.json";
    private static final String PREFS = "pulsedrop_prefs";
    private static final Pattern RX_HTTP_URL = Pattern.compile("https?://[^\\s\"'<>]+", Pattern.CASE_INSENSITIVE);

    private WebView webView;
    private TelemetryClient telemetry;
    private SharedPreferences prefs;
    private String appVersion = "1.4";
    private int appVersionCode = 14;
    private String pendingSharedUrl = "";

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        prefs = getSharedPreferences(PREFS, MODE_PRIVATE);

        try {
            PackageInfo pi = getPackageManager().getPackageInfo(getPackageName(), 0);
            if (pi.versionName != null && pi.versionName.length() > 0) appVersion = pi.versionName;
            appVersionCode = pi.versionCode;
        } catch (Throwable ignored) {}

        telemetry = new TelemetryClient(this, appVersion);
        final Thread.UncaughtExceptionHandler prev = Thread.getDefaultUncaughtExceptionHandler();
        Thread.setDefaultUncaughtExceptionHandler(new Thread.UncaughtExceptionHandler() {
            @Override public void uncaughtException(Thread t, Throwable e) {
                try { telemetry.saveCrashSync("android_uncaught", e); } catch (Throwable ignored) {}
                if (prev != null) prev.uncaughtException(t, e);
            }
        });

        captureSharedIntent(getIntent());

        webView = new WebView(this);
        webView.setBackgroundColor(Color.parseColor("#0A0B0E"));
        webView.setOverScrollMode(View.OVER_SCROLL_NEVER);

        WebSettings ws = webView.getSettings();
        ws.setJavaScriptEnabled(true);
        ws.setDomStorageEnabled(true);
        ws.setDatabaseEnabled(true);
        ws.setAllowFileAccess(false);
        ws.setAllowContentAccess(false);
        ws.setLoadWithOverviewMode(true);
        ws.setUseWideViewPort(true);
        ws.setSupportZoom(false);
        ws.setBuiltInZoomControls(false);
        ws.setUserAgentString("Mozilla/5.0 (Linux; Android 14; Mobile) Chrome/131.0.0.0 Mobile Safari/537.36");

        webView.setWebChromeClient(new WebChromeClient());
        webView.setWebViewClient(new WebViewClient() {
            @Override
            public WebResourceResponse shouldInterceptRequest(WebView view, WebResourceRequest request) {
                Uri u = request.getUrl();
                if (u != null && VIRTUAL_HOST.equalsIgnoreCase(u.getHost())) {
                    return serveAsset(u.getPath());
                }
                return super.shouldInterceptRequest(view, request);
            }

            @Override
            public boolean shouldOverrideUrlLoading(WebView view, WebResourceRequest request) {
                Uri u = request.getUrl();
                if (u == null) return false;
                if (VIRTUAL_HOST.equalsIgnoreCase(u.getHost())) return false;
                openExternalUrl(u.toString());
                return true;
            }

            @Override
            public void onPageFinished(WebView view, String url) {
                super.onPageFinished(view, url);
                deliverPendingSharedUrl();
            }
        });

        webView.addJavascriptInterface(new Bridge(), "PulseDropBridge");
        setContentView(webView);
        webView.loadUrl(START_URL);

        telemetry.recordAction("app_start", true, 0, "android");
        if (telemetry.isEnabled()) {
            telemetry.trackEventAsync("start", "android_start", null, 0, true, null);
        }
    }

    @Override
    protected void onNewIntent(Intent intent) {
        super.onNewIntent(intent);
        setIntent(intent);
        captureSharedIntent(intent);
        deliverPendingSharedUrl();
    }

    @Override
    protected void onStop() {
        super.onStop();
        if (telemetry != null) telemetry.saveSessionSummarySync();
    }

    @Override
    public void onBackPressed() {
        if (webView != null) {
            if (Build.VERSION.SDK_INT >= 19) {
                webView.evaluateJavascript("window.handleAndroidBack ? window.handleAndroidBack() : false", new android.webkit.ValueCallback<String>() {
                    @Override public void onReceiveValue(String value) {
                        if (!"true".equals(value)) {
                            MainActivity.super.onBackPressed();
                        }
                    }
                });
                return;
            }
        }
        super.onBackPressed();
    }

    private void captureSharedIntent(Intent intent) {
        if (intent == null) return;
        String action = intent.getAction();
        if (Intent.ACTION_SEND.equals(action) && intent.getType() != null && intent.getType().startsWith("text/")) {
            String raw = intent.getStringExtra(Intent.EXTRA_TEXT);
            if (raw != null) {
                Matcher m = RX_HTTP_URL.matcher(raw);
                if (m.find()) {
                    pendingSharedUrl = m.group(0);
                    if (telemetry != null) telemetry.recordAction("share_intent", true, 0, "url_received");
                }
            }
        }
    }

    private void deliverPendingSharedUrl() {
        if (pendingSharedUrl == null || pendingSharedUrl.length() == 0 || webView == null) return;
        final String u = pendingSharedUrl;
        pendingSharedUrl = "";
        runOnUiThread(new Runnable() {
            @Override public void run() {
                String safe = JSONObject.quote(u);
                if (Build.VERSION.SDK_INT >= 19) {
                    webView.evaluateJavascript("window.onSharedUrl && window.onSharedUrl(" + safe + ");", null);
                }
            }
        });
    }

    private WebResourceResponse serveAsset(String path) {
        String p = (path == null || path.length() == 0 || "/".equals(path)) ? "index.html" : path;
        while (p.startsWith("/")) p = p.substring(1);
        if (p.contains("..")) return textResp(403, "Forbidden");
        try {
            InputStream is = getAssets().open("www/" + p);
            String mime = guessMime(p);
            WebResourceResponse resp = new WebResourceResponse(mime, "UTF-8", is);
            if (Build.VERSION.SDK_INT >= 21) {
                java.util.Map<String, String> h = new java.util.HashMap<String, String>();
                h.put("Access-Control-Allow-Origin", "*");
                h.put("Cache-Control", "no-store");
                resp.setResponseHeaders(h);
            }
            return resp;
        } catch (Throwable t) {
            return textResp(404, "Not Found: " + p);
        }
    }

    private WebResourceResponse textResp(int code, String msg) {
        try {
            byte[] b = msg.getBytes("UTF-8");
            WebResourceResponse r = new WebResourceResponse("text/plain", "UTF-8", new ByteArrayInputStream(b));
            if (Build.VERSION.SDK_INT >= 21) r.setStatusCodeAndReasonPhrase(code, code == 404 ? "Not Found" : "Error");
            return r;
        } catch (Throwable t) {
            return null;
        }
    }

    private static String guessMime(String name) {
        String n = name.toLowerCase(Locale.US);
        if (n.endsWith(".html")) return "text/html";
        if (n.endsWith(".js")) return "application/javascript";
        if (n.endsWith(".css")) return "text/css";
        if (n.endsWith(".json")) return "application/json";
        if (n.endsWith(".png")) return "image/png";
        if (n.endsWith(".jpg") || n.endsWith(".jpeg")) return "image/jpeg";
        if (n.endsWith(".svg")) return "image/svg+xml";
        if (n.endsWith(".webp")) return "image/webp";
        return "application/octet-stream";
    }

    private void openExternalUrl(String url) {
        try {
            if (url == null || !(url.startsWith("http://") || url.startsWith("https://"))) return;
            Intent i = new Intent(Intent.ACTION_VIEW, Uri.parse(url));
            startActivity(i);
        } catch (Throwable t) {
            Toast.makeText(this, "Cannot open link", Toast.LENGTH_SHORT).show();
        }
    }

    public final class Bridge {
        @JavascriptInterface
        public String getAppInfo() {
            try {
                JSONObject o = new JSONObject();
                o.put("version", appVersion);
                o.put("versionCode", appVersionCode);
                o.put("lang", prefs.getString("lang", TelemetryClient.detectSystemLang()));
                o.put("theme", prefs.getString("theme", "dark"));
                o.put("quality", prefs.getString("quality", "1080p"));
                o.put("audioLang", prefs.getString("audioLang", "auto"));
                o.put("sponsorBlock", prefs.getBoolean("sponsorBlock", false));
                o.put("subtitles", prefs.getBoolean("subtitles", false));
                o.put("telemetryEnabled", telemetry.isEnabled());
                o.put("telemetryPromptShown", telemetry.isPromptShown());
                o.put("os", "Android " + Build.VERSION.RELEASE);
                o.put("api", Build.VERSION.SDK_INT);
                return o.toString();
            } catch (Throwable t) {
                return "{}";
            }
        }

        @JavascriptInterface
        public void saveSetting(String key, String value) {
            if (key == null) return;
            if ("lang".equals(key)) {
                prefs.edit().putString("lang", "en".equals(value) ? "en" : "ru").apply();
                telemetry.setLang(value);
            } else if ("theme".equals(key)) {
                prefs.edit().putString("theme", "light".equals(value) ? "light" : "dark").apply();
            } else if ("quality".equals(key) || "audioLang".equals(key)) {
                prefs.edit().putString(key, value == null ? "" : value).apply();
            } else if ("sponsorBlock".equals(key) || "subtitles".equals(key)) {
                prefs.edit().putBoolean(key, "true".equalsIgnoreCase(value)).apply();
            }
        }

        @JavascriptInterface
        public String loadQueueJson() {
            return prefs.getString("queueJson", "[]");
        }

        @JavascriptInterface
        public void saveQueueJson(String json) {
            if (json != null && json.length() < 200000) {
                prefs.edit().putString("queueJson", json).apply();
            }
        }

        @JavascriptInterface
        public String getClipboardText() {
            try {
                ClipboardManager cm = (ClipboardManager) getSystemService(Context.CLIPBOARD_SERVICE);
                if (cm != null && cm.hasPrimaryClip()) {
                    ClipData cd = cm.getPrimaryClip();
                    if (cd != null && cd.getItemCount() > 0 && cd.getItemAt(0).getText() != null) {
                        return cd.getItemAt(0).getText().toString();
                    }
                }
            } catch (Throwable ignored) {}
            return "";
        }

        @JavascriptInterface
        public void copyText(String text) {
            try {
                ClipboardManager cm = (ClipboardManager) getSystemService(Context.CLIPBOARD_SERVICE);
                if (cm != null) {
                    cm.setPrimaryClip(ClipData.newPlainText("PulseDrop", text == null ? "" : text));
                }
            } catch (Throwable ignored) {}
        }

        @JavascriptInterface
        public void shareText(String text) {
            try {
                Intent i = new Intent(Intent.ACTION_SEND);
                i.setType("text/plain");
                i.putExtra(Intent.EXTRA_TEXT, text == null ? "" : text);
                startActivity(Intent.createChooser(i, "PulseDrop"));
                telemetry.recordAction("share_cmd", true, 0, "chooser");
            } catch (Throwable t) {
                telemetry.recordAction("share_cmd", false, 0, t.getClass().getSimpleName());
            }
        }

        @JavascriptInterface
        public void openUrl(String url) {
            openExternalUrl(url);
        }

        @JavascriptInterface
        public String downloadDirectMedia(String url, String fileNameHint) {
            try {
                if (url == null || !(url.startsWith("http://") || url.startsWith("https://"))) {
                    return "{\"ok\":false,\"error\":\"invalid_url\"}";
                }
                String safeName = (fileNameHint == null || fileNameHint.length() == 0) ? "pulsedrop_media.mp4" : fileNameHint;
                safeName = safeName.replaceAll("[^a-zA-Z0-9._-]", "_");
                if (safeName.length() > 64) safeName = safeName.substring(safeName.length() - 64);

                DownloadManager dm = (DownloadManager) getSystemService(Context.DOWNLOAD_SERVICE);
                if (dm == null) return "{\"ok\":false,\"error\":\"no_download_manager\"}";
                DownloadManager.Request req = new DownloadManager.Request(Uri.parse(url));
                req.setTitle("PulseDrop: " + safeName);
                req.setNotificationVisibility(DownloadManager.Request.VISIBILITY_VISIBLE_NOTIFY_COMPLETED);
                req.setDestinationInExternalPublicDir(Environment.DIRECTORY_DOWNLOADS, "PulseDrop/" + safeName);
                long id = dm.enqueue(req);
                telemetry.recordAction("direct_download", true, 0, "dm_enqueue");
                telemetry.trackEventAsync("op", "direct_download", null, 0, true, null);
                return "{\"ok\":true,\"id\":" + id + "}";
            } catch (Throwable t) {
                telemetry.recordAction("direct_download", false, 0, t.getClass().getSimpleName());
                telemetry.trackEventAsync("error", "direct_download", t, 0, false, null);
                return "{\"ok\":false,\"error\":" + JSONObject.quote(t.getMessage() == null ? t.getClass().getSimpleName() : t.getMessage()) + "}";
            }
        }

        @JavascriptInterface
        public void fetchOEmbedAsync(final String videoUrl, final String taskId) {
            new Thread(new Runnable() {
                @Override public void run() {
                    HttpURLConnection conn = null;
                    String title = "";
                    String author = "";
                    try {
                        String api = "https://www.youtube.com/oembed?url=" + URLEncoder.encode(videoUrl, "UTF-8") + "&format=json";
                        conn = (HttpURLConnection) new URL(api).openConnection();
                        conn.setConnectTimeout(5000);
                        conn.setReadTimeout(5000);
                        if (conn.getResponseCode() == 200) {
                            BufferedReader br = new BufferedReader(new InputStreamReader(conn.getInputStream(), "UTF-8"));
                            StringBuilder sb = new StringBuilder();
                            String line;
                            while ((line = br.readLine()) != null) sb.append(line);
                            br.close();
                            JSONObject o = new JSONObject(sb.toString());
                            title = o.optString("title", "");
                            author = o.optString("author_name", "");
                        }
                    } catch (Throwable ignored) {}
                    finally { if (conn != null) conn.disconnect(); }

                    if (title.length() > 0) {
                        final String ft = JSONObject.quote(title);
                        final String fa = JSONObject.quote(author);
                        final String fid = JSONObject.quote(taskId);
                        runOnUiThread(new Runnable() {
                            @Override public void run() {
                                if (webView != null && Build.VERSION.SDK_INT >= 19) {
                                    webView.evaluateJavascript("window.onOEmbed && window.onOEmbed(" + fid + "," + ft + "," + fa + ");", null);
                                }
                            }
                        });
                    }
                }
            }).start();
        }

        @JavascriptInterface
        public void checkUpdateAsync() {
            new Thread(new Runnable() {
                @Override public void run() {
                    HttpURLConnection conn = null;
                    JSONObject res = new JSONObject();
                    try {
                        URL url = new URL(MANIFEST_URL + "?t=" + System.currentTimeMillis());
                        conn = (HttpURLConnection) url.openConnection();
                        conn.setConnectTimeout(8000);
                        conn.setReadTimeout(8000);
                        conn.setUseCaches(false);
                        conn.setRequestProperty("Cache-Control", "no-cache, no-store");
                        if (conn.getResponseCode() != 200) throw new Exception("HTTP " + conn.getResponseCode());
                        BufferedReader br = new BufferedReader(new InputStreamReader(conn.getInputStream(), "UTF-8"));
                        StringBuilder sb = new StringBuilder();
                        String line;
                        while ((line = br.readLine()) != null) sb.append(line);
                        br.close();
                        JSONObject m = new JSONObject(sb.toString());
                        String remote = m.optString("version", appVersion);
                        int cmp = compareVersions(remote, appVersion);
                        res.put("ok", true);
                        res.put("current", appVersion);
                        res.put("remote", remote);
                        res.put("newer", cmp > 0);
                        res.put("url", m.optString("androidUrl", "https://master202p-dev.github.io/PulseDrop/"));
                    } catch (Throwable t) {
                        try {
                            res.put("ok", false);
                            res.put("error", t.getMessage() == null ? "offline" : t.getMessage());
                        } catch (Throwable ignored) {}
                    } finally {
                        if (conn != null) conn.disconnect();
                    }
                    final String json = JSONObject.quote(res.toString());
                    runOnUiThread(new Runnable() {
                        @Override public void run() {
                            if (webView != null && Build.VERSION.SDK_INT >= 19) {
                                webView.evaluateJavascript("window.onUpdateCheck && window.onUpdateCheck(" + json + ");", null);
                            }
                        }
                    });
                }
            }).start();
        }

        @JavascriptInterface
        public void setTelemetryOptIn(boolean enabled, boolean markPromptShown) {
            telemetry.setOptIn(enabled, markPromptShown);
            if (enabled) telemetry.trackEventAsync("start", "android_opt_in", null, 0, true, null);
        }

        @JavascriptInterface
        public String getSampleTelemetryJson() {
            return telemetry.buildEventJson("start", "preview_sample", null, 0, true, null);
        }

        @JavascriptInterface
        public String getActionLogJson() {
            return telemetry.getActionLogArray(60).toString();
        }

        @JavascriptInterface
        public void recordAction(String action, boolean ok, long ms, String detail) {
            telemetry.recordAction(action, ok, ms, detail);
        }

        @JavascriptInterface
        public void sendLogsAsync() {
            new Thread(new Runnable() {
                @Override public void run() {
                    final boolean ok = telemetry.sendLogsNow("android_manual_send_logs");
                    runOnUiThread(new Runnable() {
                        @Override public void run() {
                            if (webView != null && Build.VERSION.SDK_INT >= 19) {
                                webView.evaluateJavascript("window.onSendLogs && window.onSendLogs(" + ok + ");", null);
                            }
                        }
                    });
                }
            }).start();
        }

        @JavascriptInterface
        public void reportJsError(String msg) {
            telemetry.recordAction("js_error", false, 0, msg == null ? "" : msg);
            if (telemetry.isEnabled()) {
                telemetry.trackEventAsync("error", "android_js_error", new RuntimeException(msg == null ? "js_error" : msg), 0, false, null);
            }
        }
    }

    private static int compareVersions(String a, String b) {
        int[] pa = parseVer(a);
        int[] pb = parseVer(b);
        for (int i = 0; i < 3; i++) {
            if (pa[i] != pb[i]) return pa[i] < pb[i] ? -1 : 1;
        }
        return 0;
    }

    private static int[] parseVer(String raw) {
        int[] out = new int[] { 0, 0, 0 };
        if (raw == null) return out;
        String s = raw.trim();
        if (s.startsWith("v") || s.startsWith("V")) s = s.substring(1);
        String[] parts = s.split("\\.");
        for (int i = 0; i < parts.length && i < 3; i++) {
            try { out[i] = Integer.parseInt(parts[i]); } catch (Throwable ignored) {}
        }
        return out;
    }
}
