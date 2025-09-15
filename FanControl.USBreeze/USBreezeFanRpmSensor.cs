using System.Collections.Generic;
using FanControl.Plugins;

namespace FanControl.USBreezePlugin
{
    public class USBreezeFanRpmSensor : IPluginSensor
    {
        private readonly int _fanIndex;

        public USBreezeFanRpmSensor(int fanIndex) => _fanIndex = fanIndex;

        public float? Value { get; private set; }

        public string Name => $"USBreeze Sensor #{_fanIndex}";

        public string Origin => $"USBreeze";

        public string Id => "USBreeze/Fan/" + _fanIndex.ToString();

        public void Update() { }

        public void UpdateFanRPM(IReadOnlyList<uint> rpm_array) { Value = rpm_array[_fanIndex]; }

    }
}
