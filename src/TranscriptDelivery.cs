using System;
using System.Threading.Tasks;

namespace GPTVoiceWindows
{
    internal enum DeliveryResult { ReadyToCopy, Copied, PasteSent, TextSent, PartialText }

    internal static class TranscriptDelivery
    {
        internal static async Task<DeliveryResult> Send(IntPtr owner, PasteTarget target, string transcript, bool autoPaste)
        {
            using (var clipboard = new ClipboardLease(owner))
            {
                bool restore = false;
                try
                {
                    if (autoPaste && target.StillFocused)
                    {
                        string text = Windows.OneLine(transcript);
                        // The shortcut can stop recording as soon as one key is released.
                        for (int i = 0; i < 8 && target.StillFocused && Windows.ModifiersDown; i++)
                            await Task.Delay(25);

                        if (text.Length > 0 && target.StillFocused && !Windows.ModifiersDown)
                        {
                            restore = target.ClipboardUnchanged && clipboard.TryWrite(target.ClipboardVersion, text, true);
                            if (restore && target.StillFocused && Windows.Paste())
                            {
                                await Task.Delay(750);
                                return DeliveryResult.PasteSent;
                            }

                            // A changed, locked or unsupported clipboard must not stop delivery
                            // to the original field. Unicode input leaves the clipboard alone.
                            if (target.StillFocused)
                            {
                                var inserted = Windows.InsertText(text);
                                if (inserted != DeliveryResult.ReadyToCopy) return inserted;
                            }
                        }
                    }

                    uint expected = restore ? clipboard.WrittenVersion : target.ClipboardVersion;
                    if (!clipboard.TryWrite(expected, transcript, false)) return DeliveryResult.ReadyToCopy;
                    restore = false; // The exact transcript is available for manual Ctrl+V.
                    return DeliveryResult.Copied;
                }
                finally
                {
                    if (restore) clipboard.Restore();
                }
            }
        }
    }
}
