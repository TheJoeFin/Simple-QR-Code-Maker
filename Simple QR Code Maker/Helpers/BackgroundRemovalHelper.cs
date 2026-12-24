using Microsoft.Windows.AI;
using Microsoft.Windows.AI.Imaging;
using System.Diagnostics;

namespace Simple_QR_Code_Maker.Helpers;

public static class BackgroundRemovalHelper
{
    private static bool? _cachedAvailability;

    /// <summary>
    /// Checks whether this device can offer background removal, without preparing the AI model.
    /// Use this to decide whether to show the feature; it never starts a model download.
    /// </summary>
    public static async Task<bool> CheckIsSupportedAsync()
    {
        if (_cachedAvailability.HasValue)
            return _cachedAvailability.Value;

        if (!RuntimeHelper.IsMSIX)
            return false;

        try
        {
            // The first call loads the Windows AI runtime, so keep it off the UI thread.
            AIFeatureReadyState state = await Task.Run(ImageObjectExtractor.GetReadyState);
            return state is AIFeatureReadyState.Ready or AIFeatureReadyState.NotReady;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Background removal support check failed: {ex.Message}");
            _cachedAvailability = false;
            return false;
        }
    }

    /// <summary>
    /// Checks whether the on-device AI background removal feature is available, preparing the
    /// model if needed, which can download it. Call this only when the user starts the feature.
    /// The result is cached for the lifetime of the application to avoid repeated
    /// expensive WinRT calls that throw when the AI workload is not installed.
    /// </summary>
    public static async Task<bool> CheckIsAvailableAsync()
    {
        if (_cachedAvailability.HasValue)
            return _cachedAvailability.Value;

        // The AI imaging capability check requires package identity.
        // When running unpackaged (e.g. from bin output), the native
        // Microsoft.Windows.AI.Imaging.dll capability check fails with
        // "Access is denied" and can hang the UI thread.
        if (!RuntimeHelper.IsMSIX)
        {
            _cachedAvailability = false;
            return false;
        }

        return await CheckIsAvailableInternalAsync();
    }

    private static async Task<bool> CheckIsAvailableInternalAsync()
    {
        try
        {
            AIFeatureReadyState state = ImageObjectExtractor.GetReadyState();
            if (state == AIFeatureReadyState.Ready)
            {
                _cachedAvailability = true;
                return true;
            }

            if (state is AIFeatureReadyState.NotSupportedOnCurrentSystem
                or AIFeatureReadyState.DisabledByUser)
            {
                _cachedAvailability = false;
                return false;
            }

            // NotReady — try to make it available
            await ImageObjectExtractor.EnsureReadyAsync();
            bool ready = ImageObjectExtractor.GetReadyState() == AIFeatureReadyState.Ready;
            _cachedAvailability = ready;
            return ready;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Background removal availability check failed: {ex.Message}");
            _cachedAvailability = false;
            return false;
        }
    }
}
