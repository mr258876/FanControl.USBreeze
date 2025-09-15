using FanControl.Plugins;

namespace FanControl.USBreezePlugin
{
    public class USBreezeFanControlSensor : IPluginControlSensor
    {
        private readonly int _fanIndex;
        private float? _fanLevel;


        public USBreezeFanControlSensor(int fanIndex) => _fanIndex = fanIndex;

        public float? Value { get; private set; }

        public string Name => $"USBreeze Fan #{_fanIndex}";

        public string Origin => $"USBreeze";

        public string Id => "USBreeze/Control/" + _fanIndex.ToString();

        public void Reset()
        {
            // set back the original control value, is there a command to get the current value we could use
            // to get the original value at the start?
        }

        public void Set(float val)
        {
            _fanLevel = val;
        }

        public void Update() { }

        public float? GetFanLevel() { return _fanLevel == null ? 0 : _fanLevel; }
        
    }
}
