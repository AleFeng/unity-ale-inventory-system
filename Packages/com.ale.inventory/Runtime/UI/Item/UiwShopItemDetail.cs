#if ATK_TMP
using UiText = TMPro.TMP_Text;
#else
using UiText = UnityEngine.UI.Text;
#endif

using Ale.Toolkit.Runtime;
using Ale.Toolkit.Runtime.UI;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ale.Inventory.Runtime.UI
{
    /// <summary>
    /// 商店道具明细显示组件（MonoBehaviour），对应背包列表项 <see cref="UiwInventoryItemDetail"/>。
    /// 在 <see cref="UiwInventoryItemBase"/>（图标 / 名称 / 品质背景 / 功能标签 / 数字格式）基础上，增加单价（多货币）、
    /// 剩余可交易次数 / 持有量、以及购买/回收次数的 +/- 选择。由 <see cref="UiwShopViewBase"/> 统一驱动。
    ///
    /// <para>「售卖」按可交易次数（货币是否充足由商店总价栏体现，不在行内钳制）选择次数；
    /// 「回收」按 min(可交易次数, 持有量) 钳制。道具缺失 / 无法交易时整体置灰、+/- 不可用，
    /// 但仍可悬停高亮、点开详情。</para>
    /// <para>左键点击本行（+/- 按钮会先接住点击）经 <see cref="InventoryRuntimeManager.ShowItemDetailPopup"/>
    /// 弹出道具详情，带本行单价与交易仓库里的持有量（<see cref="showDetailOnClick"/>）。</para>
    /// </summary>
    public class UiwShopItemDetail : UiwInventoryItemBase, IPointerClickHandler
    {
        [Header("交易信息")]
        [Tooltip("剩余可交易次数（售卖）/ 持有量（回收）文本。")]
        public UiText remainingText;
        [Tooltip("本行小计文本（单价 × 次数；次数为 0 时清空）。可空。")]
        public UiText subtotalText;

        [Header("单价")]
        [Tooltip("单价货币格子 Prefab（UiwInventoryItemSimple，多货币逐个显示）。可空。")]
        public UiwInventoryItemSimple priceCurrencyPrefab;
        [Tooltip("单价货币格子父容器。可空。")]
        public Transform priceContainer;
        [Tooltip("无货币图标容器时的单价文本回退。可空。")]
        public UiText unitPriceText;

        [Header("购买次数")]
        [Tooltip("数字计数器组件（+/- 调整交易次数，含长按连发）。")]
        public UiwNumberCounter counter;
        [Tooltip("无限可交易次数时，可选次数的上限。")]
        public int maxQuantityPerOrder = 999;
        
        [Header("详情弹窗")]
        [Tooltip("左键点击本行时弹出道具详情弹窗（显示本行单价与持有量）。")]
        public bool showDetailOnClick = true;

        [Header("置灰")]
        [Tooltip("不可交易（道具缺失 / 未持有 / 售罄）时用于整体置灰的 CanvasGroup。置灰时仍收射线（可悬停、点开详情），+/- 由 interactable 停用。可空。")]
        public CanvasGroup interactableGroup;
        [Range(0f, 1f)]
        [Tooltip("置灰时的不透明度。")]
        public float disabledAlpha = 0.4f;

        [Header("文本")]
        [Tooltip("售卖剩余次数格式：{0}=剩余, {1}=上限。")]
        public TextValue sellRemainingFormat = new TextValue("剩余 {0}/{1}");
        [Tooltip("回收持有量格式：{0}=持有量。")]
        public TextValue recycleOwnedFormat = new TextValue("持有 {0}");
        [Tooltip("售卖次数不限时的整句文本。")]
        public TextValue sellUnlimitedText = new TextValue("剩余 ∞");
        [Tooltip("限购终身有效（刷新计划为「不刷新」）时的剩余次数格式：{0}=剩余, {1}=上限。空 = 沿用售卖剩余次数格式。")]
        public TextValue sellLifetimeRemainingFormat = new TextValue("限购 {0}/{1}");
        [Tooltip("限购终身有效且已买满时的整句文本（如「已售罄」「已拥有」）。空 = 照剩余次数格式写 0。")]
        public TextValue sellLifetimeSoldOutText = new TextValue("已售罄");

        #region 运行时状态

        private UiwShopViewBase _owner;
        private Shop          _shop;
        private ShopCommodity _commodity;
        private ShopCommodityEntry _entry;   // 所属数据模型条目（选中次数的真源，回写于此）
        private ShopType      _mode;
        private int           _maxTimes;
        private bool          _tradable;
        private Dictionary<string, int> _unitPrice = new Dictionary<string, int>();
        private readonly UiwWidgetPool<UiwInventoryItemSimple> _pricePool = new UiwWidgetPool<UiwInventoryItemSimple>();
        
        /// <summary>本行绑定的商品配置。</summary>
        public ShopCommodity Commodity => _commodity;

        /// <summary>置灰组就是根 CanvasGroup 时，滚入淡入（在 <see cref="Bind"/> 之后才播）只淡到置灰的不透明度，不盖掉置灰。</summary>
        protected override float RootShowAlpha =>
            interactableGroup && interactableGroup.gameObject == gameObject && !_tradable ? disabledAlpha : 1f;

        /// <summary>是否为合成商品（未配置商品组的默认回收，结算走 RecycleItem）。</summary>
        public bool Synthetic { get; private set; }

        /// <summary>当前选择的交易次数。</summary>
        public int Times => counter ? counter.Value : 0;

        /// <summary>本行单价（货币ID → 金额）的只读视图。</summary>
        public IReadOnlyDictionary<string, int> UnitPrice => _unitPrice;

        private void Awake()
        {
            if (counter) counter.OnValueChanged += OnCounterChanged;
        }

        private void OnDestroy()
        {
            if (counter) counter.OnValueChanged -= OnCounterChanged;
        }

        /// <summary>计数器值变化（用户调整次数）：更新小计并通知 owner 重算总价。</summary>
        private void OnCounterChanged(int value)
        {
            if (_entry != null) _entry.times = value;   // 回写数据模型（虚拟滚动下选中次数的真源）
            UpdateSubtotal();
            _owner?.OnCellTimesChanged(this);
        }

        /// <summary>绑定到指定商品数据条目并刷新显示（次数取自 <see cref="ShopCommodityEntry.times"/>）。</summary>
        public void Bind(UiwShopViewBase owner, Shop shop, ShopCommodityEntry entry, ShopType mode)
        {
            _owner     = owner;
            _shop      = shop;
            _entry     = entry;
            _commodity = entry != null ? entry.commodity : null;
            _mode      = mode;
            Synthetic  = entry != null && entry.synthetic;
            gameObject.SetActive(true);
            RefreshDisplay();   // 内部据 entry.times 设置计数器（并钳制到当前最大可交易次数）
        }

        /// <summary>售卖剩余一栏：不限次数 / 终身限购（1.30.0，买满时可换整句）/ 按刷新周期限购。</summary>
        private string SellRemainingText(ShopRuntimeManager shopMgr, int remainingTrades)
        {
            if (_commodity.tradeLimit < 0) return sellUnlimitedText.ResolveText();
            if (!shopMgr.IsLifetimeLimit(_shop, _commodity))
                return string.Format(sellRemainingFormat.ResolveText(), remainingTrades, _commodity.tradeLimit);
            if (remainingTrades <= 0 && !sellLifetimeSoldOutText.IsEmpty) return sellLifetimeSoldOutText.ResolveText();
            var format = sellLifetimeRemainingFormat.IsEmpty ? sellRemainingFormat : sellLifetimeRemainingFormat;
            return string.Format(format.ResolveText(), remainingTrades, _commodity.tradeLimit);
        }

        /// <summary>设为空态（隐藏，从对象池回收时调用）。</summary>
        public void SetEmpty()
        {
            _commodity = null;
            _entry     = null;
            ClearItemLabels();
            if (counter) counter.SetValue(0, notify: false);
            gameObject.SetActive(false);
        }

        /// <summary>
        /// 左键点击：弹出本行道具的详情（本行单价 + 交易仓库里的持有量）。+/- 是按钮，点击先被它们接住，不会走到这里。
        /// 拖拽滚动列表松手时不弹。
        /// </summary>
        public void OnPointerClick(PointerEventData eventData)
        {
            if (!showDetailOnClick || _commodity == null) return;
            if (eventData == null || eventData.button != PointerEventData.InputButton.Left || eventData.dragging) return;

            var mgr = InventoryRuntimeManager.Instance;
            if (mgr == null) return;
            int owned = ShopRuntimeManager.Instance.GetOwnedCount(_shop, _commodity.itemId);
            mgr.ShowItemDetailPopup(_commodity.itemId, owned, _unitPrice);
        }

        /// <summary>设置交易次数（计数器钳制到 [0, 最大可交易]），变化时刷新本行并通知 owner 更新总价。</summary>
        public void SetTimes(int times)
        {
            if (counter) counter.SetValue(times);   // 变化经 OnCounterChanged 通知 owner
        }

        /// <summary>次数归零（同步数据模型，不触发 owner 回调；由 owner 批量重算）。</summary>
        public void ResetTimes()
        {
            if (_entry != null) _entry.times = 0;
            if (counter) counter.SetValue(0, notify: false);
            UpdateSubtotal();
        }

        /// <summary>重算剩余/持有、最大可交易、单价并刷新显示（响应刷新/库存变化）。</summary>
        public void RefreshDisplay()
        {
            if (_commodity == null) return;

            var dm      = InventoryDataManager.Instance;
            var shopMgr = ShopRuntimeManager.Instance;
            var item    = dm.GetItem(_commodity.itemId);

            // 品质背景 + 图标 + 名称 + 每次交易数量
            ApplyQualityBackground(item);
            ApplyIcon(item);
            ApplyName(item, _commodity.itemId);
            ApplyItemLabels(item);
            if (countText) countText.text = "×" + _commodity.count;

            // 单价（多货币）
            _unitPrice = shopMgr.GetUnitPrice(_shop, _commodity);
            ApplyUnitPrice();

            int remainingTrades = shopMgr.GetRemainingTrades(_shop, _commodity);
            _maxTimes = ShopTradeMath.MaxTimes(shopMgr, _shop, _commodity, _mode, maxQuantityPerOrder);
            _tradable = item != null && _maxTimes > 0;

            if (_mode == ShopType.Recycle)
            {
                int owned = shopMgr.GetOwnedCount(_shop, _commodity.itemId);
                if (remainingText) remainingText.text = string.Format(recycleOwnedFormat.ResolveText(), owned);
            }
            else // 售卖 /（等价交换占位按售卖显示）
            {
                if (remainingText) remainingText.text = SellRemainingText(shopMgr, remainingTrades);
            }

            if (counter)
            {
                counter.SetRange(0, _maxTimes);
                // 据数据模型的次数显示，并钳制到当前最大可交易次数后回写（离屏期间上限可能已下降）。
                int t = _entry != null ? Mathf.Min(_entry.times, _maxTimes) : 0;
                if (_entry != null) _entry.times = t;
                counter.SetValue(t, notify: false);
                counter.SetInteractable(_tradable);
            }
            ApplyGray(!_tradable);
            UpdateSubtotal();
        }


        #endregion

        #region 内部


        private void ApplyUnitPrice()
        {
            if (priceContainer && priceCurrencyPrefab)
            {
                _pricePool.Configure(priceCurrencyPrefab, priceContainer);
                _pricePool.Begin();
                foreach (var kv in _unitPrice)
                {
                    var cell = _pricePool.Next();
                    if (!cell) break;
                    cell.numberFormat = numberFormat;
                    cell.SetItem(kv.Key, kv.Value);
                }
                _pricePool.End();
                priceContainer.gameObject.SetActive(_unitPrice.Count > 0);
            }

            if (unitPriceText)
                unitPriceText.text = ShopPriceText.Format(numberFormat, _unitPrice, nameAttrId);
        }

        private void UpdateSubtotal()
        {
            if (subtotalText)
                subtotalText.text = Times > 0 ? ShopPriceText.Format(numberFormat, _unitPrice, nameAttrId, Times) : string.Empty;
        }

        private void ApplyGray(bool disabled)
        {
            if (interactableGroup)
            {
                interactableGroup.alpha          = disabled ? disabledAlpha : 1f;
                interactableGroup.interactable   = !disabled;
                interactableGroup.blocksRaycasts = true;   // 置灰的行照样能悬停、点开详情
            }
            // +/- 可用性由计数器按可交互状态与边界控制（见 UiwNumberCounter.SetInteractable）
        }

        #endregion

    }
}
