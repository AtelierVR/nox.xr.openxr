using Nox.XR.Calibration;

namespace Nox.XR.OpenXR {
	/// <summary>Trackers exposed by the OpenXR loader: every <c>InputDevice</c> of the runtime.</summary>
	public sealed class OpenXRTrackerProvider : InputDeviceTrackerProviderBase {
		public override string Id
			=> OpenXRLoaderProvider.DefaultId;

		public override bool IsAvailable
			=> OpenXRLoaderProvider.IsAvailable;
	}
}
