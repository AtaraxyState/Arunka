using Avalonia.Controls;
using ReactiveUI;
using System;
using System.Threading.Tasks;
using Arunka.Services;
using System.Reactive;

namespace Arunka.ViewModels
{
    public class MainWindowViewModel : ViewModelBase
    {
        private readonly GameNavigationService _gameNavigation;
        private string _status = "Ready";
        private bool _isNavigating;

        public string Status
        {
            get => _status;
            set => this.RaiseAndSetIfChanged(ref _status, value);
        }

        public bool IsNavigating
        {
            get => _isNavigating;
            set => this.RaiseAndSetIfChanged(ref _isNavigating, value);
        }

        public ReactiveCommand<Unit, Unit> StartNavigationCommand { get; }
        public ReactiveCommand<Unit, Unit> WyvernHellCommand { get; }
        public ReactiveCommand<Unit, Unit> GolemHellCommand { get; }
        public ReactiveCommand<Unit, Unit> BansheeHellCommand { get; }

        public MainWindowViewModel()
        {
            _gameNavigation = new GameNavigationService(null, status => Status = status);
            StartNavigationCommand = ReactiveCommand.CreateFromTask(StartNavigation);
            WyvernHellCommand = ReactiveCommand.CreateFromTask(() => GoToHuntHell("wyvern"));
            GolemHellCommand = ReactiveCommand.CreateFromTask(() => GoToHuntHell("golem"));
            BansheeHellCommand = ReactiveCommand.CreateFromTask(() => GoToHuntHell("banshee"));
        }

        public async Task StartNavigation()
        {
            if (IsNavigating) return;

            try
            {
                IsNavigating = true;
                Status = "Starting navigation...";

                // Example navigation sequence
                // 1. Wait for and click the "Start" button
                await _gameNavigation.WaitForTemplateAsync("templates/start_button.png");
                Status = "Clicked Start button";

                // 2. Wait for and click the "Play" button
                await _gameNavigation.WaitForTemplateAsync("templates/play_button.png");
                Status = "Clicked Play button";

                // 3. Example of a swipe to scroll
                await _gameNavigation.SwipeAsync(500, 800, 500, 200);
                Status = "Scrolled menu";

                // 4. Wait for and click a specific menu item
                await _gameNavigation.WaitForTemplateAsync("templates/menu_item.png");
                Status = "Clicked menu item";

                Status = "Navigation completed successfully";
            }
            catch (Exception ex)
            {
                Status = $"Error: {ex.Message}";
            }
            finally
            {
                IsNavigating = false;
            }
        }

        private async Task GoToHuntHell(string hunt)
        {
            if (IsNavigating) return;
            try
            {
                IsNavigating = true;
                Status = $"Navigating to {hunt} hell...";
                // Load the navigation config and patch the HuntMenu and HuntDetail for the selected hunt
                var configPath = "Config/navigation_config.json";
                _gameNavigation.LoadNavigationConfig(configPath);
                // Patch the navigation map for the selected hunt
                var huntMenu = _gameNavigation.GetType().GetField("_navigationMap", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(_gameNavigation) as System.Collections.IDictionary;
                if (huntMenu != null)
                {
                    var huntMenuList = huntMenu[Arunka.Services.NavigationState.HuntMenu] as System.Collections.IList;
                    if (huntMenuList != null && huntMenuList.Count > 1)
                    {
                        dynamic clickAction = huntMenuList[1];
                        clickAction.TemplatePath = $"templates/{hunt}_hunt.png";
                    }
                    var huntDetailList = huntMenu[Arunka.Services.NavigationState.HuntDetail] as System.Collections.IList;
                    if (huntDetailList != null && huntDetailList.Count > 0)
                    {
                        dynamic clickAction = huntDetailList[0];
                        clickAction.TemplatePath = "templates/hunt_hell.png";
                    }
                }
                await _gameNavigation.RunStateMachineAsync("MainMenu");
            }
            catch (Exception ex)
            {
                Status = $"Error: {ex.Message}";
            }
            finally
            {
                IsNavigating = false;
            }
        }
    }
} 