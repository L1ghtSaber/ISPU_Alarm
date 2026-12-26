using Android.App;
using Android.Content.PM;
using Android.OS;

namespace ISPU_Alarm;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode |
                           ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    private TaskCompletionSource<Android.Net.Uri?>? _folder;

    internal async Task<PL.Services.AudioSelection?> PickAudioFolder(CancellationToken token)
    {
        if (_folder != null) return null;
        _folder = new(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            using var intent = new Android.Content.Intent(Android.Content.Intent.ActionOpenDocumentTree);
            intent.AddFlags(Android.Content.ActivityFlags.GrantReadUriPermission);
            StartActivityForResult(intent, 5264);
            var root = await _folder.Task;
            if (root == null) return null;
            var resolver = ContentResolver!;
            return await Task.Run(() =>
            {
                var children = Android.Provider.DocumentsContract.BuildChildDocumentsUriUsingTree(root,
                    Android.Provider.DocumentsContract.GetTreeDocumentId(root));
                using var cursor = resolver.Query(children!, ["document_id", "_display_name", "mime_type", "_size"], null, null, null);
                var selection = new PL.Services.AudioSelection();
                while (cursor?.MoveToNext() == true)
                {
                    token.ThrowIfCancellationRequested();
                    string mime = cursor.GetString(2) ?? "";
                    if (mime == "vnd.android.document/directory") continue;
                    string name = cursor.GetString(1) ?? "";
                    if (!PL.Services.AudioSelection.Allowed(name) ||
                        !(mime.StartsWith("audio/", StringComparison.OrdinalIgnoreCase) ||
                          mime is "" or "application/octet-stream" or "application/ogg" or "application/x-flac"))
                    {
                        selection.Skip();
                        continue;
                    }
                    var uri = Android.Provider.DocumentsContract.BuildDocumentUriUsingTree(root, cursor.GetString(0));
                    selection.Add(name, () => Task.FromResult(resolver.OpenInputStream(uri!) ?? throw new IOException()),
                        root.ToString() ?? "", cursor.IsNull(3) ? null : cursor.GetLong(3));
                }
                return selection;
            }, token);
        }
        finally { _folder = null; }
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Android.Content.Intent? data)
    {
        base.OnActivityResult(requestCode, resultCode, data);
        if (requestCode == 5264) _folder?.TrySetResult(resultCode == Result.Ok ? data?.Data : null);
    }
}
