using FanControl.Plugins;
using HidLibrary;
using System;
using System.Linq;

namespace FanControl.USBreezePlugin
{
    public class USBreezePlugin: IPlugin2
    {
        private bool _USBreezeInitialized;
        private object _hidLock = new object();
        private static HidDevice _device;
        private USBreezeFanControlSensor[] _fanControlSensors;
        private USBreezeFanRpmSensor[] _fanRpmSensors;
        private USBreezeTempSensor[] _tempSensors;

        private byte[] _buffer;

        private int _fanCount;
        private int _sensorCount;

        public string Name => "USBreeze";
        private readonly IPluginLogger _logger;
        private readonly IPluginDialog _dialog;

        public USBreezePlugin(IPluginLogger logger, IPluginDialog dialog)
        {
            this._logger = logger;
            this._dialog = dialog;
        }

        public void Close()
        {
            if (_USBreezeInitialized)
            {
                _USBreezeInitialized = false;
                lock (_hidLock)
                {
                    if (_device != null)
                    {
                        _device.CloseDevice();
                    }
                }

                _device = null;
                _fanControlSensors = null;
                _tempSensors = null;
            }
        }

        public void Initialize()
        {
            _USBreezeInitialized = false;
            _logger.Log("USBreeze plugin loaded.");

            lock (_hidLock)
            {
                _device = UsbreezeHid.Open(0x1d50, 0x6193);

                if (_device == null) return;

                _device.OpenDevice();
                _buffer = UsbreezeHid.ReadFeature(_device, 0x01);

                _fanCount = _buffer[6];
                _sensorCount = _buffer[10];

                _USBreezeInitialized = true;

                _logger.Log("USBreeze plugin initialized, device connected.");
            }
        }

        public void Load(IPluginSensorsContainer container)
        {
            if (_USBreezeInitialized)
            {
                _fanControlSensors = Enumerable.Range(0, _fanCount).Select(i => new USBreezeFanControlSensor(i)).ToArray();

                _fanRpmSensors = Enumerable.Range(0, _fanCount).Select(i => new USBreezeFanRpmSensor(i)).ToArray();

                _tempSensors = Enumerable.Range(0, _sensorCount).Select(i => new USBreezeTempSensor(i)).ToArray();

                container.ControlSensors.AddRange(_fanControlSensors);
                container.FanSensors.AddRange(_fanRpmSensors);
                container.TempSensors.AddRange(_tempSensors);
            }
        }

        public void Update()
        {
            if (_USBreezeInitialized)
            {
                lock (_hidLock)
                {
                    var rpms = UsbreezeHid.ReadAllFanRpms(_device, _fanCount);
                    foreach (USBreezeFanRpmSensor fan in _fanRpmSensors)
                    {
                        fan.UpdateFanRPM(rpms);
                    }

                    var pwms = Enumerable.Range(0, _fanCount).Select(i => (ushort)((ushort)Math.Round((double)_fanControlSensors[i].GetFanLevel() * 10) | 0x8000)).ToArray();
                    UsbreezeHid.SetAllFanPwms(_device, pwms, _fanCount);

                    var temps = UsbreezeHid.ReadAllTemps(_device, _sensorCount);
                    foreach (USBreezeTempSensor sensor in _tempSensors)
                    {
                        sensor.UpdateTemp(temps);
                    }

                }
            }
        }
    }
}
