using System.IO;
using System.IO.Pipes;
using System.Text;
using PetCore;

namespace DeskPet;

/// <summary>Receives messages from pet-notify. Only the current Windows user can connect.</summary>
public static class PipeListener
{
    private const int MaxBytes = 16 * 1024;

    public static async Task RunAsync(Action<PetMessage> onMessage)
    {
        while (true)
        {
            try
            {
                await using var pipe = new NamedPipeServerStream(PetMessage.PipeName, PipeDirection.In, 1,
                    PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync().ConfigureAwait(false);
                using var timeout = new CancellationTokenSource(1000);
                var buffer = new byte[MaxBytes];
                int total = 0, read;
                while (total < MaxBytes && (read = await pipe.ReadAsync(buffer.AsMemory(total), timeout.Token).ConfigureAwait(false)) > 0)
                    total += read;
                if (PetMessage.FromJson(Encoding.UTF8.GetString(buffer, 0, total)) is { } message) onMessage(message);
            }
            catch (OperationCanceledException) { /* a client connected and went silent */ }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                await Task.Delay(500).ConfigureAwait(false);
            }
        }
    }
}
