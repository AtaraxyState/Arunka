using System;

namespace Arunka.Services
{
    public class NavigationAction
    {
        public required string ActionType { get; set; }  // "Click", "Swipe", "Wait"
        public string? TemplatePath { get; set; }  // For template matching
        public double Threshold { get; set; } = 0.8;  // Template matching threshold
        public int? X { get; set; }  // For direct coordinates
        public int? Y { get; set; }
        public int? StartX { get; set; }  // For swipe actions
        public int? StartY { get; set; }  // For swipe actions
        public int? EndX { get; set; }  // For swipe actions
        public int? EndY { get; set; }
        public int? Duration { get; set; }  // For swipe duration
        public int TimeoutSeconds { get; set; } = 30;
        public string? NextState { get; set; }  // State to transition to after success
        public string? ErrorState { get; set; }  // State to transition to after failure
    }
} 