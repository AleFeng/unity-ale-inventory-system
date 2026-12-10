using Ale.Inventory.Runtime;
using NUnit.Framework;

namespace Ale.Inventory.Tests
{
    /// <summary>终身限购的判定（1.30.0）：生效刷新计划为「不刷新」且有次数上限；商品自身的覆盖优先于组级。</summary>
    public class ShopLifetimeLimitTests
    {
        [Test]
        public void IsLifetimeLimit_FollowsEffectiveSchedule()
        {
            var never = new ShopCommodityGroup { guid = "g_never", refresh = new ShopRefreshSchedule { refreshType = ShopRefreshType.Never } };
            var daily = new ShopCommodityGroup { guid = "g_daily", refresh = new ShopRefreshSchedule { refreshType = ShopRefreshType.Daily } };
            var inNever = new ShopCommodity { itemId = "a", tradeLimit = 1 };
            var unlimited = new ShopCommodity { itemId = "b", tradeLimit = -1 };
            var inDaily = new ShopCommodity { itemId = "c", tradeLimit = 3 };
            var overridden = new ShopCommodity { itemId = "d", tradeLimit = 1, overrideRefresh = true,
                                                 refresh = new ShopRefreshSchedule { refreshType = ShopRefreshType.Never } };
            never.commodities.Add(inNever);
            never.commodities.Add(unlimited);
            daily.commodities.Add(inDaily);
            daily.commodities.Add(overridden);
            var shop = new Shop("shop_test");
            shop.groups.Add(never);
            shop.groups.Add(daily);
            var mgr = ShopRuntimeManager.Instance;

            Assert.IsTrue(mgr.IsLifetimeLimit(shop, inNever), "不刷新的组里、有次数上限");
            Assert.IsFalse(mgr.IsLifetimeLimit(shop, unlimited), "次数不限不算终身限购");
            Assert.IsFalse(mgr.IsLifetimeLimit(shop, inDaily), "按日刷新");
            Assert.IsTrue(mgr.IsLifetimeLimit(shop, overridden), "商品自身覆盖为不刷新");
            Assert.IsFalse(mgr.IsLifetimeLimit(shop, new ShopCommodity { itemId = "x", tradeLimit = 1 }), "不在这家店里");
        }
    }
}
