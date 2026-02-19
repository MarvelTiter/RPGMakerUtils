
using SharpDX.XInput;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;

namespace RPGMakerUtils.Controller
{
    internal class ControllerManager : INotifyPropertyChanged
    {
        /// <summary>
        /// 按键事件参数
        /// </summary>
        public class GamepadButtonEventArgs : EventArgs
        {
            public GamepadButtonFlags Button { get; }
            public int PlayerIndex { get; }
            public DateTime PressTime { get; }
            public TimeSpan HoldDuration { get; }

            public GamepadButtonEventArgs(GamepadButtonFlags button, int playerIndex,
                DateTime pressTime, TimeSpan holdDuration = default)
            {
                Button = button;
                PlayerIndex = playerIndex;
                PressTime = pressTime;
                HoldDuration = holdDuration;
            }
        }

        /// <summary>
        /// 跟踪单个按键的状态
        /// </summary>
        public class ButtonState
        {
            public bool IsPressed { get; private set; }
            public bool WasPressed { get; private set; }
            public bool JustPressed => !WasPressed && IsPressed;
            public bool JustReleased => WasPressed && !IsPressed;
            public DateTime PressTime { get; private set; }
            public TimeSpan HoldDuration => IsPressed ? DateTime.Now - PressTime : TimeSpan.Zero;

            public void Update(bool currentState)
            {
                WasPressed = IsPressed;
                IsPressed = currentState;

                if (JustPressed)
                    PressTime = DateTime.Now;
            }

            public void Reset()
            {
                IsPressed = false;
                WasPressed = false;
            }
        }

        private readonly SharpDX.XInput.Controller _controller;
        private readonly Dictionary<GamepadButtonFlags, ButtonState> _buttonStates;
        private Thread _pollingThread;
        private bool _isRunning;
        private bool _isDisposed;
        private bool isConnected;
        private static readonly Lazy<ControllerManager> instance = new Lazy<ControllerManager>(() => new ControllerManager());

        public static ControllerManager Instance => instance.Value;

        /// <summary>
        /// 按键按下事件
        /// </summary>
        public event EventHandler<GamepadButtonEventArgs> ButtonPressed;

        /// <summary>
        /// 按键释放事件
        /// </summary>
        public event EventHandler<GamepadButtonEventArgs> ButtonReleased;

        /// <summary>
        /// 控制器连接状态变化事件
        /// </summary>
        public event EventHandler<bool> ConnectionChanged;
        public event PropertyChangedEventHandler PropertyChanged;

        public bool IsConnected
        {
            get => isConnected; private set
            {
                isConnected = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(isConnected)));
            }
        }

        public ControllerManager(UserIndex playerIndex = UserIndex.One)
        {
            _controller = new SharpDX.XInput.Controller(playerIndex);
            _buttonStates = new Dictionary<GamepadButtonFlags, ButtonState>();

            // 初始化所有按键状态
            foreach (GamepadButtonFlags button in Enum.GetValues(typeof(GamepadButtonFlags)))
            {
                _buttonStates[button] = new ButtonState();
            }

            ButtonPressed += OnButtonPressed;
            ButtonReleased += OnButtonReleased;

            Start();
        }

        /// <summary>
        /// 启动轮询
        /// </summary>
        public void Start(int pollIntervalMs = 10)
        {
            if (_isRunning) return;

            _isRunning = true;
            _pollingThread = new Thread(() => PollLoop(pollIntervalMs))
            {
                IsBackground = true,
                Name = $"GamepadPolling"
            };
            _pollingThread.Start();
        }
        private void PollLoop(int intervalMs)
        {
            while (_isRunning && !_isDisposed)
            {
                try
                {
                    Update();
                    Thread.Sleep(intervalMs);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Polling error: {ex.Message}");
                }
            }
        }
        /// <summary>
        /// 更新控制器状态
        /// </summary>
        public void Update()
        {
            if (_isDisposed) return;

            if (!_controller.IsConnected)
            {
                if (IsConnected)
                {
                    IsConnected = false;
                    ConnectionChanged?.Invoke(this, false);
                    ResetAllStates();
                }
                return;
            }

            if (!IsConnected)
            {
                IsConnected = true;
                ConnectionChanged?.Invoke(this, true);
            }

            var state = _controller.GetState();
            var gamepad = state.Gamepad;
            var now = DateTime.Now;

            // 更新按键状态
            UpdateButtons(gamepad, now);

        }

        private static readonly List<GamepadButtonFlags> buttons = new List<GamepadButtonFlags>
            {
                GamepadButtonFlags.A, GamepadButtonFlags.B, GamepadButtonFlags.X, GamepadButtonFlags.Y,
                GamepadButtonFlags.LeftShoulder, GamepadButtonFlags.RightShoulder,
                GamepadButtonFlags.Back, GamepadButtonFlags.Start,
                GamepadButtonFlags.LeftThumb, GamepadButtonFlags.RightThumb,
                GamepadButtonFlags.DPadUp, GamepadButtonFlags.DPadDown,
                GamepadButtonFlags.DPadLeft, GamepadButtonFlags.DPadRight
            };
        private void UpdateButtons(Gamepad gamepad, DateTime now)
        {
            foreach (var button in buttons)
            {
                var isPressed = (gamepad.Buttons & button) != 0;
                var oldState = _buttonStates[button];
                oldState.Update(isPressed);

                if (oldState.JustPressed)
                {
                    ButtonPressed?.Invoke(this, new GamepadButtonEventArgs(
                        button, 0, now));
                }
                else if (oldState.JustReleased)
                {
                    ButtonReleased?.Invoke(this, new GamepadButtonEventArgs(
                        button, 0, oldState.PressTime, oldState.HoldDuration));
                }
            }
        }

        private void ResetAllStates()
        {
            foreach (var state in _buttonStates.Values)
            {
                state.Reset();
            }
        }

        #region 命令相关

        private readonly ConcurrentDictionary<FrameworkElement, List<BindingRegistration>> _elementBindings
            = new ConcurrentDictionary<FrameworkElement, List<BindingRegistration>>();
        private readonly ConcurrentDictionary<GamepadButtonFlags, List<BindingRegistration>> _buttonBindings
            = new ConcurrentDictionary<GamepadButtonFlags, List<BindingRegistration>>();

        private class BindingRegistration
        {
            public FrameworkElement Element { get; set; }
            public GamepadCommandBinding Binding { get; set; }
            public GamepadButtonFlags Button { get; set; }
            public bool LongPressTriggered { get; set; }
        }

        public void RegisterBinding(FrameworkElement element, GamepadCommandBinding binding, GamepadButtonFlags button)
        {
            if (element == null || binding == null) return;

            var registration = new BindingRegistration
            {
                Element = element,
                Binding = binding,
                Button = button
            };

            // 添加到元素绑定列表
            _elementBindings.AddOrUpdate(element,
                _ => new List<BindingRegistration> { registration },
                (_, list) => { list.Add(registration); return list; });

            // 添加到按钮绑定列表
            _buttonBindings.AddOrUpdate(button,
                _ => new List<BindingRegistration> { registration },
                (_, list) => { list.Add(registration); return list; });

            // 监听元素卸载
            element.Unloaded += OnElementUnloaded;
        }

        public void UnregisterBinding(FrameworkElement element, GamepadCommandBinding binding)
        {
            if (!_elementBindings.TryGetValue(element, out var bindings)) return;

            var toRemove = bindings.FirstOrDefault(b => b.Binding == binding);
            if (toRemove != null)
            {
                bindings.Remove(toRemove);
                _buttonBindings[toRemove.Button].Remove(toRemove);
            }

            if (bindings.Count == 0)
            {
                _elementBindings.TryRemove(element, out _);
                element.Unloaded -= OnElementUnloaded;
            }
        }

        private void OnElementUnloaded(object sender, RoutedEventArgs e)
        {
            if (sender is FrameworkElement element)
            {
                element.Unloaded -= OnElementUnloaded;
                _elementBindings.TryRemove(element, out _);
            }
        }

        private void OnButtonPressed(object sender, GamepadButtonEventArgs e)
        {
            ExecuteBindings(e.Button, e.PlayerIndex, TriggerMode.Pressed, e.HoldDuration);
        }

        private void OnButtonReleased(object sender, GamepadButtonEventArgs e)
        {
            ExecuteBindings(e.Button, e.PlayerIndex, TriggerMode.Released, e.HoldDuration);

            // 重置长按状态
            if (_buttonBindings.TryGetValue(e.Button, out var bindings))
            {
                foreach (var binding in bindings)
                {
                    binding.LongPressTriggered = false;
                }
            }
        }

        private void OnButtonHeld(object sender, GamepadButtonEventArgs e)
        {
            ExecuteBindings(e.Button, e.PlayerIndex, TriggerMode.Held, e.HoldDuration);
        }

        /// <summary>
        /// 检查特定按键是否按住
        /// </summary>
        public bool IsButtonHeld(GamepadButtonFlags button)
        {
            return _buttonStates.TryGetValue(button, out var state) && state.IsPressed;
        }

        private void ExecuteBindings(GamepadButtonFlags button, int playerIndex,
            TriggerMode triggerMode, TimeSpan holdDuration)
        {
            if (!_buttonBindings.TryGetValue(button, out var bindings)) return;

            foreach (var registration in bindings)
            {
                if (!registration.Element.IsVisible)
                {
                    continue;
                }
                var binding = registration.Binding;
                // 检查触发模式
                if (binding.TriggerMode != triggerMode) continue;

                // 检查玩家索引
                if (binding.PlayerIndex >= 0 && binding.PlayerIndex != playerIndex) continue;

                // 检查长按时长
                if (binding.TriggerMode == TriggerMode.Pressed &&
                    binding.MinHoldDuration > 0 &&
                    holdDuration.TotalSeconds < binding.MinHoldDuration)
                {
                    continue;
                }

                ExecuteCommand(binding, registration.Element);
            }
        }

        private void ExecuteCommand(GamepadCommandBinding binding, FrameworkElement element)
        {
            if (binding.Command == null) return;

            element.Dispatcher.Invoke(() =>
            {
                Debug.WriteLine(element.Tag);
            });

            // 在UI线程执行
            if (element.Dispatcher.CheckAccess())
            {
                InvokeCommand(binding);
            }
            else
            {
                element.Dispatcher.Invoke(() => InvokeCommand(binding));
            }
        }

        private void InvokeCommand(GamepadCommandBinding binding)
        {
            if (binding.Command.CanExecute(binding.CommandParameter))
            {
                binding.Command.Execute(binding.CommandParameter);
            }
        }

        #endregion
    }
}