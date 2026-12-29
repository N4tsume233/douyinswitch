using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Forms;

namespace DouyinSwitch
{
    static class SparkAutomation
    {
        static AutomationElement[] Named(AutomationElement window, string label)
        {
            return window.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.NameProperty, label))
                .Cast<AutomationElement>().Where(el => !el.Current.IsOffscreen && el.Current.IsEnabled).ToArray();
        }

        static bool InHeader(AutomationElement root, AutomationElement el)
        {
            var area = root.Current.BoundingRectangle;
            var box = el.Current.BoundingRectangle;
            return !area.IsEmpty && !box.IsEmpty && box.X > area.X + area.Width * .27 &&
                box.Y >= area.Y && box.Y < area.Y + Math.Min(210, area.Height * .34);
        }

        static AutomationElement ConfirmHeader(AutomationElement root, string name)
        {
            var matches = Named(root, name).Where(el => InHeader(root, el)).ToArray();
            if (matches.Length != 1) return null;
            return matches[0];
        }

        static bool Invoke(AutomationElement element)
        {
            object pattern;
            if (element.TryGetCurrentPattern(InvokePattern.Pattern, out pattern)) { ((InvokePattern)pattern).Invoke(); return true; }
            if (element.TryGetCurrentPattern(SelectionItemPattern.Pattern, out pattern)) { ((SelectionItemPattern)pattern).Select(); return true; }
            return false;
        }

        static AutomationElement SingleComposer(AutomationElement root)
        {
            var area = root.Current.BoundingRectangle;
            var candidates = root.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit))
                .Cast<AutomationElement>().Where(el => {
                    var box = el.Current.BoundingRectangle;
                    return !el.Current.IsOffscreen && el.Current.IsEnabled && !box.IsEmpty && box.Y > area.Y + area.Height * .55 && box.X > area.X + area.Width * .27;
                }).ToArray();
            return candidates.Length == 1 ? candidates[0] : null;
        }

        public static string Run(WindowTarget target, string name, string body, bool transmit, Action beforeSend = null)
        {
            var window = AutomationElement.FromHandle(target.Handle);
            if (ConfirmHeader(window, name) == null)
            {
                var list = Named(window, name).Where(el => !InHeader(window, el) &&
                    el.Current.BoundingRectangle.X < window.Current.BoundingRectangle.X + window.Current.BoundingRectangle.Width * .42).ToArray();
                if (list.Length == 1)
                {
                    var item = list[0];
                    if (!Invoke(item))
                    {
                        var parent = TreeWalker.ControlViewWalker.GetParent(item);
                        if (parent != null && (parent.Current.ControlType == ControlType.ListItem || parent.Current.ControlType == ControlType.Button)) Invoke(parent);
                    }
                    Thread.Sleep(450);
                }
            }
            if (ConfirmHeader(window, name) == null) throw new InvalidOperationException("无法唯一核对会话标题。请在对应账号打开目标私信再试。");
            var composer = SingleComposer(window);
            object value;
            if (composer == null || !composer.TryGetCurrentPattern(ValuePattern.Pattern, out value) || ((ValuePattern)value).Current.IsReadOnly)
                throw new InvalidOperationException("当前客户端未暴露可用的聊天输入框，操作已停止。");
            var editor = (ValuePattern)value;
            if (!string.IsNullOrWhiteSpace(editor.Current.Value)) throw new InvalidOperationException("会话里有草稿，请先处理草稿。");
            if (!transmit) return "已定位「" + name + "」和输入框。未发送消息。";
            editor.SetValue(body);
            var verifiedEditor = SingleComposer(window);
            object verifiedValue;
            var send = Named(window, "发送").Where(el => el.Current.ControlType == ControlType.Button &&
                !el.Current.BoundingRectangle.IsEmpty && el.Current.BoundingRectangle.Y > window.Current.BoundingRectangle.Y + window.Current.BoundingRectangle.Height * .55).ToArray();
            object sendPattern;
            if (ConfirmHeader(window, name) == null || verifiedEditor == null ||
                !verifiedEditor.TryGetCurrentPattern(ValuePattern.Pattern, out verifiedValue) || ((ValuePattern)verifiedValue).Current.Value != body ||
                send.Length != 1 || !send[0].TryGetCurrentPattern(InvokePattern.Pattern, out sendPattern))
                return "未触发发送。请在抖音中检查当前会话和草稿。";
            if (beforeSend != null) beforeSend();
            ((InvokePattern)sendPattern).Invoke();
            return SparkContacts.Triggered + "。请在抖音核实消息和火花状态。";
        }
    }

}
