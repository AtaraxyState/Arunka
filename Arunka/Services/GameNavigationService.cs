using OpenCvSharp;
using SharpAdbClient;
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Linq;
using Newtonsoft.Json;
using System.Threading;

namespace Arunka.Services
{
    public class NullReceiver : IShellOutputReceiver
    {
        public void AddOutput(string line) { }
        public bool ParsesErrors => false;
        public void Flush() { }
    }

    public class GameNavigationService
    {
        private readonly AdbClient _adbClient;
        private readonly DeviceData _device;
        private NavigationState _currentState;
        private Dictionary<NavigationState, List<NavigationAction>> _navigationMap;
        private Action<string> _statusCallback;
        private readonly AdbConfig _config;

        public GameNavigationService(string configPath = "Config/adb_config.json", Action<string> statusCallback = null)
        {
            _statusCallback = statusCallback;
            _config = LoadConfig(configPath);
            _adbClient = new AdbClient();
            ConnectToBlueStacks();
            _device = _adbClient.GetDevices().First();
            _currentState = NavigationState.Initial;
            _navigationMap = new Dictionary<NavigationState, List<NavigationAction>>();
        }

        private AdbConfig LoadConfig(string configPath)
        {
            try
            {
                var json = File.ReadAllText(configPath);
                return JsonConvert.DeserializeObject<AdbConfig>(json);
            }
            catch (Exception ex)
            {
                throw new Exception($"Failed to load ADB configuration from {configPath}", ex);
            }
        }

        public void LoadNavigationConfig(string configPath)
        {
            var json = File.ReadAllText(configPath);
            _navigationMap = JsonConvert.DeserializeObject<Dictionary<string, List<NavigationAction>>>(json)
                .ToDictionary(kvp => Enum.Parse<NavigationState>(kvp.Key), kvp => kvp.Value);
        }

        private void ConnectToBlueStacks()
        {
            try
            {
                var settings = _config.AdbSettings;
                var connectionString = $"{settings.Host}:{settings.DefaultPort}";
                
                // Set ADB server path if BlueStacks path is available
                if (settings.BlueStacksPaths.TryGetValue(settings.DefaultEmulator, out string adbPath))
                {
                    if (File.Exists(adbPath))
                    {
                        AdbServer.Instance.StartServer(adbPath, false);
                    }
                }

                _adbClient.Connect(connectionString);
                UpdateStatus($"Connected to BlueStacks at {connectionString}");
            }
            catch (Exception ex)
            {
                throw new Exception("Failed to connect to BlueStacks. Make sure BlueStacks is running and ADB is enabled.", ex);
            }
        }

        private void UpdateStatus(string message)
        {
            _statusCallback?.Invoke(message);
        }

        public async Task<Mat> CaptureScreenAsync()
        {
            var settings = _config.AdbSettings.ScreenshotSettings;
            string remotePath = "/sdcard/screencap.png";
            await _adbClient.ExecuteRemoteCommandAsync($"screencap -p {remotePath}", _device, new NullReceiver(), CancellationToken.None);
            using (var service = new SyncService(_adbClient, _device))
            using (var ms = new MemoryStream())
            {
                service.Pull(remotePath, ms, null, CancellationToken.None);
                ms.Position = 0;
                return Mat.FromStream(ms, ImreadModes.Color);
            }
        }

        public async Task TapAsync(int x, int y)
        {
            var duration = _config.AdbSettings.InputSettings.DefaultTapDuration;
            await _adbClient.ExecuteRemoteCommandAsync($"input tap {x} {y}", _device, new NullReceiver(), CancellationToken.None);
            await Task.Delay(duration);
        }

        public async Task<bool> FindAndClickTemplateAsync(string templatePath, double threshold = 0.8)
        {
            using var screen = await CaptureScreenAsync();
            using var template = new Mat(templatePath);
            using var result = new Mat();

            Cv2.MatchTemplate(screen, template, result, TemplateMatchModes.CCoeffNormed);
            double minVal, maxVal;
            Point minLoc, maxLoc;
            Cv2.MinMaxLoc(result, out minVal, out maxVal, out minLoc, out maxLoc);

            if (maxVal >= threshold)
            {
                int centerX = maxLoc.X + template.Width / 2;
                int centerY = maxLoc.Y + template.Height / 2;
                await TapAsync(centerX, centerY);
                return true;
            }

            return false;
        }

        public async Task SwipeAsync(int startX, int startY, int endX, int endY, int? duration = null)
        {
            var swipeDuration = duration ?? _config.AdbSettings.InputSettings.DefaultSwipeDuration;
            await _adbClient.ExecuteRemoteCommandAsync(
                $"input swipe {startX} {startY} {endX} {endY} {swipeDuration}",
                _device,
                new NullReceiver(),
                CancellationToken.None);
            await Task.Delay(_config.AdbSettings.InputSettings.DefaultWaitBetweenActions);
        }

        public async Task ExecuteActionAsync(NavigationAction action)
        {
            UpdateStatus($"Executing action: {action.ActionType}");

            try
            {
                switch (action.ActionType.ToLower())
                {
                    case "click":
                        if (action.TemplatePath != null)
                        {
                            if (!await FindAndClickTemplateAsync(action.TemplatePath, action.Threshold))
                            {
                                throw new Exception($"Template {action.TemplatePath} not found");
                            }
                        }
                        else if (action.X.HasValue && action.Y.HasValue)
                        {
                            await TapAsync(action.X.Value, action.Y.Value);
                        }
                        break;

                    case "swipe":
                        if (!action.StartX.HasValue || !action.StartY.HasValue || 
                            !action.EndX.HasValue || !action.EndY.HasValue)
                        {
                            throw new Exception("Swipe action requires start and end coordinates");
                        }
                        await SwipeAsync(
                            action.StartX.Value, 
                            action.StartY.Value, 
                            action.EndX.Value, 
                            action.EndY.Value, 
                            action.Duration);
                        break;

                    case "wait":
                        if (action.TemplatePath != null)
                        {
                            var startTime = DateTime.Now;
                            while ((DateTime.Now - startTime).TotalSeconds < action.TimeoutSeconds)
                            {
                                if (await FindAndClickTemplateAsync(action.TemplatePath, action.Threshold))
                                {
                                    return;
                                }
                                await Task.Delay(_config.AdbSettings.InputSettings.DefaultWaitBetweenActions);
                            }
                            throw new TimeoutException($"Template {action.TemplatePath} not found within {action.TimeoutSeconds} seconds");
                        }
                        else
                        {
                            await Task.Delay(action.Duration ?? _config.AdbSettings.InputSettings.DefaultWaitBetweenActions);
                        }
                        break;

                    default:
                        throw new Exception($"Unknown action type: {action.ActionType}");
                }

                if (!string.IsNullOrEmpty(action.NextState))
                {
                    _currentState = Enum.Parse<NavigationState>(action.NextState);
                }
            }
            catch (Exception ex)
            {
                if (!string.IsNullOrEmpty(action.ErrorState))
                {
                    _currentState = Enum.Parse<NavigationState>(action.ErrorState);
                }
                else
                {
                    _currentState = NavigationState.Error;
                }
                throw;
            }
        }

        public async Task RunStateMachineAsync(string startState = "MainMenu")
        {
            _currentState = Enum.Parse<NavigationState>(startState);
            while (_currentState != NavigationState.Completed && _currentState != NavigationState.Error)
            {
                if (!_navigationMap.ContainsKey(_currentState))
                {
                    UpdateStatus($"No navigation actions defined for state: {_currentState}");
                    _currentState = NavigationState.Error;
                    break;
                }
                foreach (var action in _navigationMap[_currentState])
                {
                    await ExecuteActionAsync(action);
                }
            }
            if (_currentState == NavigationState.Completed)
            {
                UpdateStatus("Navigation completed successfully.");
            }
            else if (_currentState == NavigationState.Error)
            {
                UpdateStatus("Navigation failed.");
            }
        }

        public async Task<bool> WaitForTemplateAsync(string templatePath, double threshold = 0.8, int timeoutSeconds = 30)
        {
            var startTime = DateTime.Now;
            while ((DateTime.Now - startTime).TotalSeconds < timeoutSeconds)
            {
                if (await FindAndClickTemplateAsync(templatePath, threshold))
                {
                    return true;
                }
                await Task.Delay(_config.AdbSettings.InputSettings.DefaultWaitBetweenActions);
            }
            return false;
        }
    }
} 