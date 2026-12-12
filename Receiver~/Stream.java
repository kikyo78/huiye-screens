import android.media.MediaCodec;
import android.media.MediaFormat;
import android.net.LocalServerSocket;
import android.net.LocalSocket;
import android.os.Handler;
import android.os.HandlerThread;
import android.view.Surface;
import android.view.SurfaceControl;
import java.io.DataInputStream;
import java.io.DataOutputStream;
import java.nio.ByteBuffer;

/**
 * Runs on the cooler's small Android computer, started with app_process; nothing is installed and nothing else is stopped. Shows a live H.264 stream from the PC as a layer above the original picture.
 * It always ends by itself, and then the original picture is back: when the PC hangs up, after 3 s without a new picture, or after the time limit (first argument in seconds; 0 = none).
 * In: int number, int length, data. Out: int number of every picture that was really shown.
 */
public class Stream {
    static volatile long last = System.nanoTime() + 10_000_000_000L; // 10 s for the PC to connect

    public static void main(String[] a) throws Exception {
        android.os.Looper.prepareMainLooper(); // MediaCodec callbacks need one
        long limit = Long.parseLong(a[0]), begin = System.nanoTime();
        new Thread(() -> { while (System.nanoTime() - last < 3_000_000_000L && (limit <= 0 || System.nanoTime() - begin < limit * 1_000_000_000L)) try { Thread.sleep(100); } catch (InterruptedException e) { } System.exit(0); }).start();
        SurfaceControl layer = new SurfaceControl.Builder().setName("rainforest").setBufferSize(2240, 1080).setOpaque(true).build();
        LocalServerSocket server = new LocalServerSocket("rainforest");
        System.out.println("ready"); System.out.flush();
        LocalSocket pc = server.accept();
        DataInputStream in = new DataInputStream(new java.io.BufferedInputStream(pc.getInputStream(), 1 << 20));
        DataOutputStream out = new DataOutputStream(pc.getOutputStream());
        MediaCodec dec = MediaCodec.createDecoderByType("video/avc");
        MediaFormat f = MediaFormat.createVideoFormat("video/avc", 2240, 1080);
        f.setInteger(MediaFormat.KEY_PRIORITY, 0);
        f.setInteger(MediaFormat.KEY_MAX_INPUT_SIZE, 2 << 20);
        HandlerThread h = new HandlerThread("shown"); h.start();
        dec.configure(f, new Surface(layer), null, 0);
        dec.setOnFrameRenderedListener((c, us, ns) -> { last = System.nanoTime(); try { out.writeInt((int) (us / 1000)); } catch (Exception e) { System.exit(0); } }, new Handler(h.getLooper()));
        dec.start();
        System.out.println("decoder " + dec.getName()); System.out.flush();
        new Thread(() -> { MediaCodec.BufferInfo i = new MediaCodec.BufferInfo(); boolean first = true; while (true) { int b = dec.dequeueOutputBuffer(i, 100_000); if (b < 0) continue; dec.releaseOutputBuffer(b, true); if (first) { first = false; new SurfaceControl.Transaction().setLayer(layer, 0x7ffffff0).setVisibility(layer, true).apply(); } } }).start();
        byte[] d = new byte[2 << 20];
        try {
            while (true) {
                int n = in.readInt(), len = in.readInt();
                if (len < 0 || len > d.length) System.exit(1);
                in.readFully(d, 0, len);
                int b = dec.dequeueInputBuffer(-1);
                ByteBuffer q = dec.getInputBuffer(b); q.clear(); q.put(d, 0, len);
                dec.queueInputBuffer(b, 0, len, n * 1000L, 0);
            }
        } catch (java.io.IOException e) { System.exit(0); }
    }
}
