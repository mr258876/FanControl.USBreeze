using System.Collections.Generic;
using FanControl.Plugins;

namespace FanControl.USBreezePlugin
{
    public class USBreezeTempSensor : IPluginSensor
    {
        private readonly int _sensorIndex;

        public USBreezeTempSensor(int sensorIndex) => _sensorIndex = sensorIndex;

        public float? Value { get; private set; }

        public string Name => $"USBreeze Temp Sensor #{_sensorIndex}";

        public string Origin => $"USBreeze";

        public string Id => "USBreeze/TempSensor/" + _sensorIndex.ToString();

        public void Update() { }

        public void UpdateTemp(IReadOnlyList<short> temp_array) { Value = (float)(temp_array[_sensorIndex] / 10.0); }
    }
}
