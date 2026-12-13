#if ATK_TMP
using UiText = TMPro.TMP_Text;
#else
using UiText = UnityEngine.UI.Text;
#endif

using Ale.Toolkit.Runtime.UI;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Ale.Inventory.Runtime.UI
{
    /// <summary>
    /// 槽位列表显示组件。显示一个槽位列表的名称，并展示该列表的所有装备槽。
    /// 支持两种装备槽布局方式（<see cref="DisplayMode"/>，在 Inspector 切换；切到对应模式只显示该模式需配置的字段）：
    /// <list type="bullet">
    /// <item><b>自动</b>：在 <see cref="slotContainer"/>（通常挂 HorizontalLayoutGroup）下按 <see cref="slotPrefab"/>
    /// 实例化该列表的全部装备槽，排列方向由 <see cref="autoArrangement"/> 定。</item>
    /// <item><b>手动</b>：用户在本物体层级下自行摆放好 <see cref="UiwEquipmentSlot"/> 物体，
    /// 通过 <see cref="manualSlots"/>（槽位 ID → 装备槽）逐一指定绑定关系，可实现完全自由的 UI 排版与表现。</item>
    /// </list>
    /// 由 <see cref="UiwEquipmentGroupPanel"/>（或装备选择面板）通过 <see cref="Bind"/> 驱动。
    /// </summary>
    public class UiwEquipmentSlotList : MonoBehaviour
    {
        /// <summary>装备槽布局方式。</summary>
        public enum DisplayMode
        {
            /// <summary>自动：按槽位列表配置实例化全部装备槽（默认）。</summary>
            Auto = 0,
            /// <summary>手动：用户手动摆放装备槽物体，按槽位 ID 逐一绑定。</summary>
            Manual = 1,
        }

        /// <summary>自动模式下装备槽的排列方向。</summary>
        public enum AutoArrangement
        {
            /// <summary>从左到右（默认）。</summary>
            LeftToRight = 0,
            /// <summary>从右到左。</summary>
            RightToLeft = 1,
            /// <summary>从上到下。</summary>
            TopToBottom = 2,
            /// <summary>从下到上。</summary>
            BottomToTop = 3,
        }

        /// <summary>手动模式下的一条「槽位 ID → 装备槽」绑定。</summary>
        [Serializable]
        public class ManualSlotBinding
        {
            [Tooltip("槽位列表配置中的槽位 ID（须与某装备槽的 ID 一致）。")]
            public string slotId;
            [Tooltip("层级中手动摆放的装备槽物体。")]
            public UiwEquipmentSlot slot;
        }

        [Header("槽位列表")]
        [Tooltip("槽位列表名称文本（可选）。")]
        public UiText nameText;

        [Header("布局方式")]
        [Tooltip("装备槽布局方式：自动按配置实例化，或手动摆放并按槽位 ID 绑定。")]
        public DisplayMode displayMode = DisplayMode.Auto;

        [Tooltip("装备槽预制体（UiwEquipmentSlot）。")]
        public UiwEquipmentSlot slotPrefab;
        [Tooltip("装备槽父节点（通常挂 HorizontalLayoutGroup）。为空则用本物体。")]
        public Transform slotContainer;
        [Tooltip("自动模式下装备槽的排列方向：从左到右（默认）、从右到左、从上到下、从下到上。\n" +
                 "绑定时据此设置装备槽父节点上的布局组：横向用 HorizontalLayoutGroup、纵向用 VerticalLayoutGroup" +
                 "（类型不符时替换，边距、间距、对齐等设置照搬），反向用布局组的 Reverse Arrangement。\n" +
                 "父节点上没有这两种布局组时不处理。")]
        public AutoArrangement autoArrangement = AutoArrangement.LeftToRight;

        [Tooltip("手动绑定：每条指定一个槽位 ID 与层级中对应的装备槽物体。需自行在层级中摆放装备槽位置。")]
        public List<ManualSlotBinding> manualSlots = new List<ManualSlotBinding>();

        private readonly UiwWidgetPool<UiwEquipmentSlot> _slotPool = new UiwWidgetPool<UiwEquipmentSlot>();

        /// <summary>自动模式下已实例化的装备槽（含被隐藏的）。</summary>
        private IReadOnlyList<UiwEquipmentSlot> Slots => _slotPool.Items;

        /// <summary>所属装备组 ID。</summary>
        public string GroupId { get; private set; }
        /// <summary>槽位列表 ID。</summary>
        public string SlotListId { get; private set; }

        /// <summary>本列表中某装备槽被左键点击。</summary>
        public event Action<UiwEquipmentSlot> SlotClicked;
        /// <summary>本列表中某装备槽被右键点击。</summary>
        public event Action<UiwEquipmentSlot> SlotRightClicked;

        /// <summary>绑定到某装备组的某槽位列表定义并刷新所有装备槽。</summary>
        public void Bind(string groupId, EquipmentSlotList def)
        {
            GroupId    = groupId;
            SlotListId = def != null ? def.id : null;

            if (nameText)
                nameText.text = def != null
                    ? def.ResolveDisplayName()
                    : string.Empty;

            if (displayMode == DisplayMode.Manual)
                BindManual(groupId, def);
            else
                BindAuto(groupId, def);
        }

        /// <summary>刷新所有已激活装备槽的显示。</summary>
        public void Refresh()
        {
            if (displayMode == DisplayMode.Manual)
            {
                foreach (var b in manualSlots)
                    if (b != null && b.slot && b.slot.gameObject.activeSelf) b.slot.Refresh();
            }
            else
            {
                foreach (var s in Slots)
                    if (s && s.gameObject.activeSelf) s.Refresh();
            }
        }

        /// <summary>设置当前选中的装备槽（仅该槽显示选中指示，其余清除）。传 null 清除全部。</summary>
        public void SetSelectedSlot(string slotId)
        {
            if (displayMode == DisplayMode.Manual)
            {
                foreach (var b in manualSlots)
                    if (b != null && b.slot)
                        b.slot.SetSelected(b.slot.gameObject.activeSelf && !string.IsNullOrEmpty(slotId) && b.slot.SlotId == slotId);
            }
            else
            {
                foreach (var s in Slots)
                    if (s) s.SetSelected(s.gameObject.activeSelf && !string.IsNullOrEmpty(slotId) && s.SlotId == slotId);
            }
        }

        #region 自动模式（按配置实例化装备槽）

        private void BindAuto(string groupId, EquipmentSlotList def)
        {
            var container = slotContainer ? slotContainer : transform;
            ApplyArrangement(container);
            _slotPool.Configure(slotPrefab, container);
            _slotPool.Begin();

            int n = def != null ? def.slots.Count : 0;
            for (int i = 0; i < n; i++)
            {
                var s = _slotPool.Next(out bool created);
                if (!s) break;
                if (created)   // 仅新实例订阅一次，复用的不重复订阅
                {
                    s.Clicked      += OnSlotClicked;
                    s.RightClicked += OnSlotRightClicked;
                }

                if (def != null) s.Bind(groupId, def, def.slots[i]);
            }

            _slotPool.End();
        }

        /// <summary>
        /// 按 <see cref="autoArrangement"/> 设置装备槽父节点上的横向 / 纵向布局组：轴向不符时换成另一种（设置照搬），再设是否反向。
        /// 父节点上没有这两种布局组（网格布局、自定义布局或不用布局组）时不处理。
        /// </summary>
        private void ApplyArrangement(Transform container)
        {
            var group = container.GetComponent<HorizontalOrVerticalLayoutGroup>();
            if (!group)
            {
                if (autoArrangement != AutoArrangement.LeftToRight)
                    Debug.LogWarning(
                        $"[UiwEquipmentSlotList] 装备槽父节点「{container.name}」上没有 HorizontalLayoutGroup / VerticalLayoutGroup，排列方向「{autoArrangement}」不生效。",
                        this);
                return;
            }

            bool vertical = autoArrangement == AutoArrangement.TopToBottom || autoArrangement == AutoArrangement.BottomToTop;
            if ((group is VerticalLayoutGroup) != vertical)
            {
                // 横向与纵向是两种组件，同一物体上只能挂一个布局组：记下设置，换掉组件后写回。
                var old = group;
                var padding = old.padding;
                float spacing = old.spacing;
                var alignment = old.childAlignment;
                bool controlW = old.childControlWidth, controlH = old.childControlHeight;
                bool scaleW = old.childScaleWidth, scaleH = old.childScaleHeight;
                bool expandW = old.childForceExpandWidth, expandH = old.childForceExpandHeight;
                DestroyImmediate(old);

                group = vertical
                    ? container.gameObject.AddComponent<VerticalLayoutGroup>()
                    : (HorizontalOrVerticalLayoutGroup)container.gameObject.AddComponent<HorizontalLayoutGroup>();
                group.padding = padding;
                group.spacing = spacing;
                group.childAlignment = alignment;
                group.childControlWidth = controlW;
                group.childControlHeight = controlH;
                group.childScaleWidth = scaleW;
                group.childScaleHeight = scaleH;
                group.childForceExpandWidth = expandW;
                group.childForceExpandHeight = expandH;
            }

            group.reverseArrangement = autoArrangement == AutoArrangement.RightToLeft || autoArrangement == AutoArrangement.BottomToTop;
        }

        #endregion

        #region 手动模式（用户摆放装备槽，按槽位 ID 绑定）

        private void BindManual(string groupId, EquipmentSlotList def)
        {
            foreach (var b in manualSlots)
            {
                if (b == null || b.slot == null) continue;

                if (def != null && TryLocateSlot(def, b.slotId, out var slotDef))
                {
                    b.slot.gameObject.SetActive(true);
                    // 防止重复订阅：先解绑再绑定（手动装备槽不会被销毁重建，Bind 可能多次调用）。
                    b.slot.Clicked      -= OnSlotClicked;
                    b.slot.RightClicked -= OnSlotRightClicked;
                    b.slot.Clicked      += OnSlotClicked;
                    b.slot.RightClicked += OnSlotRightClicked;
                    b.slot.Bind(groupId, def, slotDef);
                }
                else
                {
                    Debug.LogWarning(
                        $"[UiwEquipmentSlotList] 手动绑定失败：槽位列表「{(def != null ? def.id : SlotListId)}」中找不到槽位 ID「{b.slotId}」。",
                        this);
                }
            }
        }

        /// <summary>在槽位列表定义中按槽位 ID 定位装备槽定义。</summary>
        private static bool TryLocateSlot(EquipmentSlotList def, string slotId, out EquipmentSlot slotDef)
        {
            slotDef = null;
            if (def == null || string.IsNullOrEmpty(slotId) || def.slots == null) return false;
            foreach (var s in def.slots)
            {
                if (s != null && s.id == slotId)
                {
                    slotDef = s;
                    return true;
                }
            }
            return false;
        }

        #endregion

        private void OnSlotClicked(UiwEquipmentSlot s)      => SlotClicked?.Invoke(s);
        private void OnSlotRightClicked(UiwEquipmentSlot s) => SlotRightClicked?.Invoke(s);
    }
}
