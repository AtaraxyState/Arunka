using System.Collections.Generic;

namespace Arunka.Services
{
    public class AdbConfig
    {
        public required AdbSettings AdbSettings { get; set; }
    }

    public class AdbSettings
    {
        public required string DefaultPort { get; set; }
        public required string Host { get; set; }
        public int ConnectionTimeout { get; set; }
        public required Dictionary<string, string> BlueStacksPaths { get; set; }
        public required string DefaultEmulator { get; set; }
        public required ScreenshotSettings ScreenshotSettings { get; set; }
        public required InputSettings InputSettings { get; set; }
    }

    public class ScreenshotSettings
    {
        public required string Format { get; set; }
        public int Quality { get; set; }
        public int CompressionLevel { get; set; }
    }

    public class InputSettings
    {
        public int DefaultSwipeDuration { get; set; }
        public int DefaultTapDuration { get; set; }
        public int DefaultWaitBetweenActions { get; set; }
    }
} 