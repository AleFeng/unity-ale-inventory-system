using System.Collections.Generic;
using Ale.Inventory.Runtime;
using Ale.Inventory.Runtime.UI;
using NUnit.Framework;
using UnityEngine;

namespace Ale.Inventory.Tests
{
    /// <summary>装备候选列表：候选记下来源槽位，格子绑上后右键菜单的目标有效（1.27.1）。</summary>
    public class EquipmentCandidateListTests
    {
        /// <summary>暴露受保护的汇总与绑定，测试不必搭运行时管理器。</summary>
        private class Probe : UiwEquipmentCandidateList
        {
            public static List<EquipmentCandidateEntry> Collect(IReadOnlyList<string> invIds,
                Dictionary<string, List<RuntimeItemSlot>> slots, System.Func<string, bool> accepts)
                => CollectCandidates(invIds, id => slots[id], accepts);

            public void Bind(UiwInventoryItemCell cell, EquipmentCandidateEntry entry) => BindCell(cell, entry);
        }

        private readonly List<GameObject> _roots = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _roots) if (go) Object.DestroyImmediate(go);
            _roots.Clear();
        }

        [Test]
        public void Collect_RecordsFirstSourceSlot_AndSumsAcrossInventories()
        {
            var slots = new Dictionary<string, List<RuntimeItemSlot>>
            {
                { "inv_a", new List<RuntimeItemSlot> { new RuntimeItemSlot("a0", null, 0), new RuntimeItemSlot("a1", "eq_x", 1),
                                                       new RuntimeItemSlot("a2", "eq_y", 2), new RuntimeItemSlot("a3", "eq_x", 1) } },
                { "inv_b", new List<RuntimeItemSlot> { new RuntimeItemSlot("b1", "eq_x", 3), new RuntimeItemSlot("b2", "eq_z", 1),
                                                       new RuntimeItemSlot("b3", "eq_w", 1) } },
            };

            var result = Probe.Collect(new[] { "inv_a", "inv_b" }, slots, id => id != "eq_z");

            Assert.AreEqual(3, result.Count, "空槽跳过，eq_z 被槽位限制挡掉");
            Assert.AreEqual(("inv_a", "a1", "eq_x", 5), (result[0].sourceInv, result[0].slotId, result[0].itemId, result[0].count),
                            "来源取第一个持有的仓库与槽位，数量跨仓库合计");
            Assert.AreEqual(("inv_a", "a2", "eq_y", 2), (result[1].sourceInv, result[1].slotId, result[1].itemId, result[1].count));
            Assert.AreEqual(("inv_b", "b3", "eq_w", 1), (result[2].sourceInv, result[2].slotId, result[2].itemId, result[2].count),
                            "只在后面的仓库里有的，来源就是那个仓库");
        }

        [Test]
        public void BindCell_BindsSourceSlot_SoContextTargetIsValid()
        {
            var listGo = new GameObject("CandidateList");
            _roots.Add(listGo);
            var probe = listGo.AddComponent<Probe>();
            var cellGo = new GameObject("Cell", typeof(RectTransform));
            _roots.Add(cellGo);
            var cell = cellGo.AddComponent<UiwInventoryItemCell>();

            probe.Bind(cell, new EquipmentCandidateEntry("inv_a", "eq_x", 5, "a1"));

            Assert.AreEqual("inv_a", cell.InventoryId);
            Assert.AreEqual("a1", cell.BoundSlotId);
            Assert.AreEqual(5, cell.DisplayedCount, "格子显示合计持有量");
            Assert.IsTrue(new ItemContextTarget(cell.InventoryId, cell.BoundSlotId, cell.ItemId, cell.DisplayedCount).IsValid,
                          "右键菜单的目标有效（原先槽位为空，菜单直接不弹）");
        }
    }
}
