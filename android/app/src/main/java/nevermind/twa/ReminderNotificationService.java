package nevermind.twa;

import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.os.Build;

import com.google.androidbrowserhelper.trusted.DelegationService;

/**
 * Shows the notifications of the web application. The library puts them on a channel of default importance,
 * which neither appears over other applications nor vibrates; a reminder has to be noticed.
 * The user can still change all of this in the settings of the phone.
 */
public class ReminderNotificationService extends DelegationService {
    // Android ignores later changes of an existing channel: use a new id when its settings change.
    private static final String CHANNEL = "reminders";

    @Override
    public boolean onNotifyNotificationWithChannel(String platformTag, int platformId, Notification notification, String channelName) {
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.O) {
            return super.onNotifyNotificationWithChannel(platformTag, platformId, notification, channelName);
        }
        NotificationManager manager = getSystemService(NotificationManager.class);
        NotificationChannel channel = new NotificationChannel(CHANNEL, getString(R.string.channel_reminders), NotificationManager.IMPORTANCE_HIGH);
        channel.enableVibration(true);
        channel.setVibrationPattern(new long[] {0, 250, 120, 250});
        manager.createNotificationChannel(channel);
        if (!manager.areNotificationsEnabled() || manager.getNotificationChannel(CHANNEL).getImportance() == NotificationManager.IMPORTANCE_NONE) {
            return false;
        }
        manager.notify(platformTag, platformId, Notification.Builder.recoverBuilder(this, notification)
                .setChannelId(CHANNEL)
                .setCategory(Notification.CATEGORY_REMINDER)
                // The browser marks its notifications as private, which hides the text on a locked screen.
                .setVisibility(Notification.VISIBILITY_PUBLIC)
                .build());
        return true;
    }
}
