using SharpDX.XInput;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace RPGMakerUtils.Controller
{
    internal class GamepadBindings
    {
        #region A 键绑定

        public static readonly DependencyProperty GamepadAProperty =
            DependencyProperty.RegisterAttached(
                "GamepadA",
                typeof(ICommand),
                typeof(GamepadBindings),
                new PropertyMetadata(null, (d, e) => OnGamepadBindingChanged(GamepadButtonFlags.A, d, e)));

        public static ICommand GetGamepadA(DependencyObject obj) =>
            (ICommand)obj.GetValue(GamepadAProperty);

        public static void SetGamepadA(DependencyObject obj, ICommand value) =>
            obj.SetValue(GamepadAProperty, value);


        public static object GetGamepadAParameter(DependencyObject obj)
        {
            return (object)obj.GetValue(GetGamepadAParameterProperty);
        }

        public static void SetGetGamepadAParameter(DependencyObject obj, object value)
        {
            obj.SetValue(GetGamepadAParameterProperty, value);
        }

        // Using a DependencyProperty as the backing store for MyProperty.  This enables animation, styling, binding, etc...
        public static readonly DependencyProperty GetGamepadAParameterProperty =
            DependencyProperty.RegisterAttached("GetGamepadAParameter", typeof(object), typeof(GamepadBindings), new PropertyMetadata(0));

        #endregion

        #region B 键绑定

        public static readonly DependencyProperty GamepadBProperty =
            DependencyProperty.RegisterAttached(
                "GamepadB",
                typeof(ICommand),
                typeof(GamepadBindings),
                new PropertyMetadata(null, (d, e) => OnGamepadBindingChanged(GamepadButtonFlags.B, d, e)));

        public static ICommand GetGamepadB(DependencyObject obj) =>
            (ICommand)obj.GetValue(GamepadBProperty);

        public static void SetGamepadB(DependencyObject obj, ICommand value) =>
            obj.SetValue(GamepadBProperty, value);


        public static object GetGamepadBParameter(DependencyObject obj)
        {
            return (object)obj.GetValue(GetGamepadBParameterProperty);
        }

        public static void SetGetGamepadBParameter(DependencyObject obj, object value)
        {
            obj.SetValue(GetGamepadBParameterProperty, value);
        }

        // Using a DependencyProperty as the backing store for MyProperty.  This enables animation, styling, binding, etc...
        public static readonly DependencyProperty GetGamepadBParameterProperty =
            DependencyProperty.RegisterAttached("GetGamepadBParameter", typeof(object), typeof(GamepadBindings), new PropertyMetadata(0));

        #endregion

        private static void OnGamepadBindingChanged(GamepadButtonFlags button, DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is FrameworkElement element)
            {
                if (e.OldValue is ICommand oldBinding)
                {
                    var p = GetGamepadAParameter(d);
                    var binding = new GamepadCommandBinding(oldBinding)
                    {
                        CommandParameter = p
                    };
                    ControllerManager.Instance.UnregisterBinding(element, binding);
                }

                if (e.NewValue is ICommand newBinding)
                {
                    var p = GetGamepadAParameter(d);
                    var binding = new GamepadCommandBinding(newBinding)
                    {
                        CommandParameter = p
                    };
                    ControllerManager.Instance.RegisterBinding(element, binding, button);
                }
            }
        }
    }

    /// <summary>
    /// 游戏手柄命令绑定配置
    /// </summary>
    public class GamepadCommandBinding
    {
        /// <summary>
        /// 要执行的命令
        /// </summary>
        public ICommand Command { get; set; }

        /// <summary>
        /// 命令参数
        /// </summary>
        public object CommandParameter { get; set; }

        /// <summary>
        /// 触发时机（按下/释放/按住）
        /// </summary>
        public TriggerMode TriggerMode { get; set; } = TriggerMode.Pressed;

        /// <summary>
        /// 最小按住时长（秒），用于长按检测
        /// </summary>
        public double MinHoldDuration { get; set; } = 0;

        /// <summary>
        /// 玩家索引（0-3），-1表示所有玩家
        /// </summary>
        public int PlayerIndex { get; set; } = -1;

        public GamepadCommandBinding() { }

        public GamepadCommandBinding(ICommand command, object parameter = null,
            TriggerMode mode = TriggerMode.Pressed)
        {
            Command = command;
            CommandParameter = parameter;
            TriggerMode = mode;
        }


        public override int GetHashCode()
        {
            return Command.GetHashCode();
        }
    }

    /// <summary>
    /// 触发模式枚举
    /// </summary>
    public enum TriggerMode
    {
        /// <summary>
        /// 按键按下时触发
        /// </summary>
        Pressed,

        /// <summary>
        /// 按键释放时触发
        /// </summary>
        Released,

        /// <summary>
        /// 按键按住时每帧触发
        /// </summary>
        Held,

        /// <summary>
        /// 长按超过MinHoldDuration时触发（仅一次）
        /// </summary>
        LongPress
    }
}


