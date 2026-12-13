using System.Collections.Generic;
using Ale.Inventory.Runtime;
using Ale.Inventory.Runtime.UI;
using Ale.Toolkit.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace Ale.Inventory.Tests
{
    /// <summary>
    /// 商品格的置灰与滚入淡入（1.32.1）：列表在绑定之后才播淡入，置灰组是根 CanvasGroup 时淡入只淡到置灰的不透明度；
    /// 置灰组在子节点时根照旧淡到 1。数据库为空，道具查不到 = 不可交易，绑定时置灰。
    /// </summary>
    public class ShopItemGrayFadeTests
    {
        private readonly List<GameObject> _roots = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _roots) if (go) Object.DestroyImmediate(go);
            _roots.Clear();
        }

        private UiwShopItemDetail NewCell(bool grayOnRoot, out CanvasGroup root, out CanvasGroup gray)
        {
            var go = new GameObject("ShopItem", typeof(RectTransform), typeof(CanvasGroup));
            _roots.Add(go);
            root = go.GetComponent<CanvasGroup>();
            gray = root;
            if (!grayOnRoot)
            {
                var child = new GameObject("Content", typeof(RectTransform), typeof(CanvasGroup));
                child.transform.SetParent(go.transform, false);
                gray = child.GetComponent<CanvasGroup>();
            }
            var cell = go.AddComponent<UiwShopItemDetail>();
            cell.interactableGroup = gray;
            return cell;
        }

        private static void BindMissingItem(UiwShopItemDetail cell)
        {
            var commodity = new ShopCommodity { itemId = "missing_item", tradeLimit = 1 };
            var group = new ShopCommodityGroup { guid = "g_gray" };
            group.commodities.Add(commodity);
            var shop = new Shop("shop_gray_test");
            shop.groups.Add(group);
            cell.Bind(null, shop, new ShopCommodityEntry(commodity, false), ShopType.Sell);
        }

        [Test]
        public void ShowFade_GrayOnRoot_EndsAtDisabledAlpha()
        {
            var cell = NewCell(true, out var root, out _);
            BindMissingItem(cell);
            Assert.AreEqual(cell.disabledAlpha, root.alpha, 1e-4f, "绑定时置灰");

            cell.PlayShowFade();
            ToolkitTween.Kill(root, complete: true);

            Assert.AreEqual(cell.disabledAlpha, root.alpha, 1e-4f, "淡入后仍置灰");
            Assert.IsFalse(root.interactable);
        }

        [Test]
        public void ShowFade_GrayOnChild_RootEndsAtOne()
        {
            var cell = NewCell(false, out var root, out var gray);
            BindMissingItem(cell);

            cell.PlayShowFade();
            ToolkitTween.Kill(root, complete: true);

            Assert.AreEqual(1f, root.alpha, 1e-4f, "根照旧淡到 1");
            Assert.AreEqual(cell.disabledAlpha, gray.alpha, 1e-4f, "子节点的置灰不受淡入影响");
        }
    }
}
