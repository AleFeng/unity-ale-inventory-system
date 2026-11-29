using System.Collections.Generic;
using Ale.Inventory.Runtime.UI;
using Ale.Toolkit.Runtime;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Ale.Inventory.Tests
{
    /// <summary>道具详情弹窗的单价覆盖与数量格式、道具显示组件的悬停高亮（1.25.0）。</summary>
    public class ItemDetailPopupTests
    {
        private readonly List<GameObject> _roots = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _roots) if (go) Object.DestroyImmediate(go);
            _roots.Clear();
        }

        private GameObject New(string name, Transform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform));
            if (parent) go.transform.SetParent(parent, false);
            else _roots.Add(go);
            return go;
        }

        private UiwInventoryItemSimple NewSimple(string name, Transform parent = null)
        {
            var go = New(name, parent);
            var cell = go.AddComponent<UiwInventoryItemSimple>();
            cell.iconImage = New("Icon", go.transform).AddComponent<Image>();
            cell.countText = New("Count", go.transform).AddComponent<TextMeshProUGUI>();
            return cell;
        }

        /// <summary>详情行：图标、数量、价格区（货币格子模板未激活）。数据库为空，道具查不到 = 没有价格属性。</summary>
        private UiwInventoryItemDetail NewDetail(Transform parent)
        {
            var go = New("Detail", parent);
            var detail = go.AddComponent<UiwInventoryItemDetail>();
            detail.iconImage = New("Icon", go.transform).AddComponent<Image>();
            detail.countText = New("Count", go.transform).AddComponent<TextMeshProUGUI>();
            var template = NewSimple("PriceCell");
            template.gameObject.SetActive(false);
            detail.priceCurrencyPrefab = template;
            detail.priceContainer = New("Price", go.transform).transform;
            return detail;
        }

        private UiwItemDetailPopup NewPopup(out UiwInventoryItemDetail detail)
        {
            var root = New("Popup");
            detail = NewDetail(root.transform);
            var popup = root.AddComponent<UiwItemDetailPopup>();
            popup.detail = detail;
            return popup;
        }

        private static List<string> ShownPrices(UiwInventoryItemDetail detail)
        {
            var texts = new List<string>();
            foreach (Transform t in detail.priceContainer)
                if (t.gameObject.activeSelf) texts.Add(t.GetComponent<UiwInventoryItemSimple>().countText.text);
            return texts;
        }

        [Test]
        public void Popup_UnitPrice_ReplacesItemPrice()
        {
            var popup = NewPopup(out var detail);
            popup.Show("eq_unknown", 3, new Dictionary<string, int> { { "credit", 380 } });

            Assert.IsTrue(popup.IsOpen);
            Assert.IsTrue(detail.priceContainer.gameObject.activeSelf, "传了单价：价格区显示，不看道具有没有价格属性");
            CollectionAssert.AreEqual(new[] { "380" }, ShownPrices(detail));
        }

        [Test]
        public void Popup_WithoutUnitPrice_ItemWithoutPrice_HidesPrice()
        {
            var popup = NewPopup(out var detail);
            popup.Show("eq_unknown", 3);

            Assert.IsFalse(detail.priceContainer.gameObject.activeSelf, "没传单价、道具也没有价格 → 价格区隐藏");
        }

        [Test]
        public void Popup_CountFormat_WrapsCount()
        {
            var popup = NewPopup(out var detail);
            Assert.AreEqual("{0}", popup.countFormat.ResolveText(), "默认格式只写数字，与旧版一致");
            popup.Show("eq_unknown", 7);
            Assert.AreEqual("7", detail.countText.text);

            popup.countFormat = new TextValue("持有 {0}");
            popup.Show("eq_unknown", 7);
            Assert.AreEqual("持有 7", detail.countText.text);
        }

        [Test]
        public void Popup_ReopenWithoutUnitPrice_DropsPreviousPrice()
        {
            var popup = NewPopup(out var detail);
            popup.Show("eq_unknown", 1, new Dictionary<string, int> { { "credit", 380 } });
            popup.Show("eq_unknown", 1);

            Assert.IsFalse(detail.priceContainer.gameObject.activeSelf, "上一次的单价不能带到下一次");
        }

        [Test]
        public void Hover_FadesToHoverAlpha_AndClears()
        {
            var cell = NewSimple("Row");
            var border = New("HoverBorder", cell.transform).AddComponent<Image>();
            border.color = new Color(0f, 0.9f, 1f, 0f);
            cell.hoverBorder = border;
            cell.hoverAlpha = 0.1f;
            cell.hoverFadeDuration = 0f;   // 时长 0：补间瞬间到位，编辑模式下不用推进时间

            cell.OnPointerEnter(new PointerEventData(null));
            Assert.AreEqual(0.1f, border.color.a, 1e-5f, "悬停淡入到 hoverAlpha");

            cell.OnPointerExit(new PointerEventData(null));
            Assert.AreEqual(0f, border.color.a, 1e-5f, "移开淡出");

            cell.OnPointerEnter(new PointerEventData(null));
            cell.ClearHoverHighlight();
            Assert.AreEqual(0f, border.color.a, 1e-5f, "停用 / 回收时复位");
        }
    }
}
