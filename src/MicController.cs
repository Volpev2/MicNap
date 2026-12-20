// Mutes or unmutes every active microphone (capture endpoint) at system level and keeps them
// that way: Windows tells us about mute changes and about devices plugged in or removed.
//
// Threading: Core Audio calls our callbacks on its own threads. Microsoft's docs say not to call
// Core Audio back from inside those callbacks, so every callback only posts a small job to the
// UI thread, and all real work (enumerating, muting) happens there.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using MicNap.CoreAudio;

namespace MicNap
{
    internal sealed class MicController : IDisposable
    {
        // Safety net: while blocked, check every few seconds that every mic is still muted,
        // in case a notification was lost (e.g. the Windows audio service restarted).
        private const int WatchdogIntervalMs = 10_000;

        private readonly SynchronizationContext _ui;
        private readonly List<Endpoint> _endpoints = new();
        private readonly NotificationClient _notificationClient;
        private readonly VolumeCallback _volumeCallback;
        private readonly System.Windows.Forms.Timer _watchdog;

        // Our own mute calls carry this id, so we can tell them apart from changes made by others.
        private Guid _eventContext = Guid.NewGuid();

        private IMMDeviceEnumerator? _enumerator;
        private bool _notificationsRegistered;
        private bool _refreshQueued;
        private bool _disposed;

        public MicController(SynchronizationContext uiContext)
        {
            _ui = uiContext;
            _notificationClient = new NotificationClient(this);
            _volumeCallback = new VolumeCallback(this);
            _watchdog = new System.Windows.Forms.Timer { Interval = WatchdogIntervalMs };
            _watchdog.Tick += (_, _) => Watchdog();
        }

        /// <summary>Raised on the UI thread when Blocked or the number of microphones changes.</summary>
        public event EventHandler? StateChanged;

        /// <summary>Raised on the UI thread with a short message when something went wrong.</summary>
        public event EventHandler<string>? Problem;

        /// <summary>True when MicNap keeps every microphone muted.</summary>
        public bool Blocked { get; private set; }

        public int MicrophoneCount => _endpoints.Count;

        /// <summary>Connects to Core Audio and reads the current state: blocked if every mic is already muted.</summary>
        public void Start()
        {
            EnsureEnumerator();
            RefreshDevices(applyState: false);
            Blocked = _endpoints.Count > 0 && AllMuted();
            _watchdog.Start();
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        public void Toggle() => SetBlocked(!Blocked);

        public void SetBlocked(bool blocked)
        {
            if (!EnsureEnumerator())
            {
                return;
            }

            Blocked = blocked;
            ApplyToAll();
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _watchdog.Stop();
            _watchdog.Dispose();
            ReleaseEndpoints();

            if (_enumerator != null)
            {
                if (_notificationsRegistered)
                {
                    TryCom(() => _enumerator.UnregisterEndpointNotificationCallback(_notificationClient));
                    _notificationsRegistered = false;
                }

                SafeRelease(_enumerator);
                _enumerator = null;
            }
        }

        // ---- Core Audio work (UI thread only) -------------------------------------------------

        private bool EnsureEnumerator()
        {
            if (_enumerator != null)
            {
                return true;
            }

            try
            {
                _enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
                _notificationsRegistered = _enumerator.RegisterEndpointNotificationCallback(_notificationClient) == 0;
                return true;
            }
            catch (Exception ex) when (ex is COMException or InvalidCastException)
            {
                _enumerator = null;
                ReportProblem("The Windows audio service isn't responding. Trying again shortly.");
                return false;
            }
        }

        private void RefreshDevices(bool applyState)
        {
            ReleaseEndpoints();

            if (_enumerator == null)
            {
                return;
            }

            IMMDeviceCollection? collection = null;
            try
            {
                if (_enumerator.EnumAudioEndpoints(EDataFlow.eCapture, DeviceState.Active, out collection) != 0
                    || collection.GetCount(out uint count) != 0)
                {
                    ReportProblem("Couldn't read the list of microphones.");
                    return;
                }

                for (uint i = 0; i < count; i++)
                {
                    if (collection.Item(i, out IMMDevice device) != 0)
                    {
                        continue;
                    }

                    try
                    {
                        AddEndpoint(device);
                    }
                    finally
                    {
                        SafeRelease(device);
                    }
                }
            }
            catch (COMException)
            {
                ReportProblem("Couldn't read the list of microphones.");
            }
            finally
            {
                SafeRelease(collection);
            }

            if (applyState)
            {
                ApplyToAll();
            }

            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        private void AddEndpoint(IMMDevice device)
        {
            Guid iid = AudioIids.IAudioEndpointVolume;
            if (device.Activate(ref iid, ClsCtx.All, IntPtr.Zero, out object instance) != 0)
            {
                return;
            }

            var volume = (IAudioEndpointVolume)instance;
            bool listening = volume.RegisterControlChangeNotify(_volumeCallback) == 0;
            _endpoints.Add(new Endpoint(volume, listening));
        }

        private void ReleaseEndpoints()
        {
            foreach (Endpoint endpoint in _endpoints)
            {
                if (endpoint.Listening)
                {
                    TryCom(() => endpoint.Volume.UnregisterControlChangeNotify(_volumeCallback));
                }

                SafeRelease(endpoint.Volume);
            }

            _endpoints.Clear();
        }

        /// <summary>Sets every microphone to the current state (muted when blocked, unmuted otherwise).</summary>
        private void ApplyToAll()
        {
            bool failed = false;
            foreach (Endpoint endpoint in _endpoints)
            {
                failed |= !TryCom(() => endpoint.Volume.SetMute(Blocked, ref _eventContext));
            }

            if (failed)
            {
                // Usually a device that was just unplugged: read the list again.
                QueueRefresh();
            }
        }

        private bool AllMuted()
        {
            foreach (Endpoint endpoint in _endpoints)
            {
                bool muted = false;
                if (!TryCom(() => endpoint.Volume.GetMute(out muted)) || !muted)
                {
                    return false;
                }
            }

            return true;
        }

        private void Watchdog()
        {
            if (_disposed)
            {
                return;
            }

            if (_enumerator == null)
            {
                if (EnsureEnumerator())
                {
                    RefreshDevices(applyState: true);
                }

                return;
            }

            if (Blocked && !AllMuted())
            {
                ApplyToAll();
            }
        }

        // ---- Jobs posted from Core Audio threads -----------------------------------------------

        private void QueueRefresh()
        {
            if (_refreshQueued)
            {
                return;
            }

            _refreshQueued = true;
            _ui.Post(_ =>
            {
                _refreshQueued = false;
                if (!_disposed)
                {
                    // A new mic gets the current state; a removed one is forgotten.
                    RefreshDevices(applyState: Blocked);
                }
            }, null);
        }

        private void OnMuteChangedByOthers(bool muted)
        {
            if (_disposed || muted || !Blocked)
            {
                return;
            }

            // Someone (an app, Windows, the keyboard's mic key) unmuted a mic while we are blocking:
            // mute it again and refresh the icon and tooltip.
            ApplyToAll();
            StateChanged?.Invoke(this, EventArgs.Empty);
        }

        private void ReportProblem(string message) => Problem?.Invoke(this, message);

        // ---- Helpers -----------------------------------------------------------------------------

        /// <summary>Runs a COM call that returns an HRESULT; false on a failure code or a COM exception.</summary>
        private static bool TryCom(Func<int> call)
        {
            try
            {
                return call() >= 0;
            }
            catch (Exception ex) when (ex is COMException or InvalidComObjectException or InvalidCastException)
            {
                return false;
            }
        }

        private static void SafeRelease(object? comObject)
        {
            if (comObject != null && Marshal.IsComObject(comObject))
            {
                try
                {
                    Marshal.FinalReleaseComObject(comObject);
                }
                catch (ArgumentException)
                {
                    // Already released.
                }
            }
        }

        private sealed record Endpoint(IAudioEndpointVolume Volume, bool Listening);

        // ---- COM callbacks (called by Windows on its own threads) -------------------------------

        private sealed class NotificationClient : IMMNotificationClient
        {
            private readonly MicController _owner;

            public NotificationClient(MicController owner) => _owner = owner;

            public void OnDeviceStateChanged(string deviceId, uint newState) => _owner.PostRefresh();

            public void OnDeviceAdded(string deviceId) => _owner.PostRefresh();

            public void OnDeviceRemoved(string deviceId) => _owner.PostRefresh();

            public void OnDefaultDeviceChanged(EDataFlow flow, ERole role, string? defaultDeviceId)
            {
                // Not needed: MicNap handles every microphone, not only the default one.
            }

            public void OnPropertyValueChanged(string deviceId, PropertyKey key)
            {
                // Not needed (fires often, e.g. for names and formats).
            }
        }

        private sealed class VolumeCallback : IAudioEndpointVolumeCallback
        {
            private readonly MicController _owner;

            public VolumeCallback(MicController owner) => _owner = owner;

            public int OnNotify(IntPtr notifyData)
            {
                if (notifyData == IntPtr.Zero)
                {
                    return 0;
                }

                Guid context = Marshal.PtrToStructure<Guid>(notifyData);
                if (context == _owner._eventContext)
                {
                    return 0; // Our own change.
                }

                bool muted = Marshal.ReadInt32(notifyData, 16) != 0;
                _owner._ui.Post(_ => _owner.OnMuteChangedByOthers(muted), null);
                return 0;
            }
        }

        private void PostRefresh() => _ui.Post(_ => QueueRefresh(), null);
    }
}
