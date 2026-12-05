using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace CadAutomation.Services;

[SupportedOSPlatform("windows")]
public static class ComMemoryCleaner
{
  /// <summary>
  /// Releases a COM object so the Inventor process doesn't keep references alive after a job.
  /// Safe to call with null or with a non-COM object.
  /// </summary>
  public static void Release(object? comObject)
  {
    if (comObject is null || !Marshal.IsComObject(comObject))
      return;

    try
    {
      Marshal.FinalReleaseComObject(comObject);
    }
    catch
    {
      // The object may already be disconnected (e.g. Inventor exited). Nothing left to free.
    }
  }
}
