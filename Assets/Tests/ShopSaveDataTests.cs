using System.Collections.Generic;
using Ale.Inventory.Runtime;
using NUnit.Framework;

namespace Ale.Inventory.Tests
{
    /// <summary>商店存档只写已交易的进度（1.29.2）：查询过、没成交的商品不进存档，成交过的原样保留。</summary>
    public class ShopSaveDataTests
    {
        [TearDown]
        public void TearDown() => ShopRuntimeManager.Instance.ResetAll();

        private static ShopCommodityProgress Progress(string commodity, int traded, long ticks)
            => new ShopCommodityProgress("grp", commodity) { tradedCount = traded, lastRefreshTicks = ticks };

        [Test]
        public void GetSaveData_SkipsUntradedProgressAndEmptyShops()
        {
            var traded = new ShopRuntimeState("shop_a");
            traded.progresses.Add(Progress("a1", 0, 100));
            traded.progresses.Add(Progress("a2", 3, 200));
            var browsedOnly = new ShopRuntimeState("shop_b");
            browsedOnly.progresses.Add(Progress("b1", 0, 300));
            ShopRuntimeManager.Instance.LoadSaveData(new List<ShopRuntimeState> { traded, browsedOnly });

            var save = ShopRuntimeManager.Instance.GetSaveData();

            Assert.AreEqual(1, save.Count, "只逛过、没成交的店不写");
            Assert.AreEqual("shop_a", save[0].shopId);
            Assert.AreEqual(1, save[0].progresses.Count, "成交 0 次的进度不写");
            var p = save[0].progresses[0];
            Assert.AreEqual("a2", p.commodityKey);
            Assert.AreEqual(3, p.tradedCount);
            Assert.AreEqual(200, p.lastRefreshTicks, "成交过的进度原样保留刷新时间");

            p.tradedCount = 99;
            Assert.AreEqual(3, ShopRuntimeManager.Instance.GetSaveData()[0].progresses[0].tradedCount, "返回的是深拷贝");
        }
    }
}
