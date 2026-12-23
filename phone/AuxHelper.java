import android.content.*;
import android.media.*;
import android.os.*;
import java.io.*;
import java.lang.reflect.*;

// Runs on the phone while AuxShift is connected. Nothing is installed.
// Commands, one per line:
//   hold        take audio focus, so playing apps pause as they do for a phone call
//   free        give it back; apps that were playing resume
//   key <name>  media key: play-pause, next, previous
//   ping        answered with "pong 1" while something plays, else "pong 0"; also tells the laptop the phone is still reachable
public class AuxHelper {
    static class ShellContext extends ContextWrapper {
        ShellContext(Context c) { super(c); }
        public String getPackageName() { return "com.android.shell"; }
        public String getOpPackageName() { return "com.android.shell"; }
        public Context getApplicationContext() { return this; }
        public AttributionSource getAttributionSource() { return new AttributionSource.Builder(2000).setPackageName("com.android.shell").build(); }
        public int getDeviceId() { return 0; }
    }

    static boolean held;

    static void key(String name) throws Exception {
        if (name.matches("[a-z-]+")) Runtime.getRuntime().exec(new String[] { "cmd", "media_session", "dispatch", name }).waitFor();
    }

    public static void main(String[] a) throws Exception {
        Looper.prepareMainLooper();
        Class<?> at = Class.forName("android.app.ActivityThread");
        Constructor<?> k = at.getDeclaredConstructor();
        k.setAccessible(true);
        Object t = k.newInstance();
        Field f = at.getDeclaredField("sCurrentActivityThread");
        f.setAccessible(true);
        f.set(null, t);
        Context c = new ShellContext((Context) at.getDeclaredMethod("getSystemContext").invoke(t));
        Constructor<AudioManager> mk = AudioManager.class.getDeclaredConstructor(Context.class);
        mk.setAccessible(true);
        AudioManager m = mk.newInstance(c);
        AudioFocusRequest r = new AudioFocusRequest.Builder(AudioManager.AUDIOFOCUS_GAIN_TRANSIENT)
            .setAudioAttributes(new AudioAttributes.Builder().setUsage(AudioAttributes.USAGE_MEDIA).build())
            .setOnAudioFocusChangeListener(x -> { if (x < 0) held = false; }, new Handler(Looper.getMainLooper())).build();
        Thread in = new Thread(() -> {
            try {
                BufferedReader b = new BufferedReader(new InputStreamReader(System.in));
                String l;
                while ((l = b.readLine()) != null) {
                    try {
                        if (l.equals("ping")) System.out.println("pong " + (m.isMusicActive() ? 1 : 0));
                        else if (l.equals("hold")) { held = m.requestAudioFocus(r) == 1; System.out.println("held " + held); }
                        else if (l.equals("free")) { m.abandonAudioFocusRequest(r); held = false; System.out.println("freed"); }
                        else if (l.startsWith("key ")) key(l.substring(4));
                    } catch (Throwable e) { System.out.println("error " + e); }
                }
            } catch (IOException e) { }
            // Connection gone while paused: keep apps paused instead of letting them blare from the phone's speaker.
            try { if (held) { key("pause"); Thread.sleep(300); } } catch (Exception e) { }
            System.exit(0);
        });
        in.start();
        System.out.println("ready");
        Looper.loop();
    }
}
