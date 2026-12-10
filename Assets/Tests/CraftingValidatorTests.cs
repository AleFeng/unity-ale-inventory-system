using System.Collections.Generic;
using System.Reflection;
using Ale.Inventory.Runtime;
using Ale.Toolkit.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace Ale.Inventory.Tests
{
    /// <summary>制作蓝图的可用性校验（1.30.0）：宿主判定不可用的蓝图可制作次数为 0、不能制作，未注入时照旧。</summary>
    public class CraftingValidatorTests
    {
        private const string Inv = "inv_test";
        private const string Mat = "mat_test";

        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private GameObject _host;

        /// <summary>编辑模式不调 Awake，仓库运行时单例要手动建：挂组件后反射调 Awake 登记实例（没挂数据库，Init 直接返回）。</summary>
        [SetUp]
        public void SetUp()
        {
            _host = new GameObject("InventoryRuntimeManager (test)");
            var mgr = _host.AddComponent<InventoryRuntimeManager>();
            typeof(ToolkitMonoSingleton<InventoryRuntimeManager>).GetMethod("Awake", Any).Invoke(mgr, null);
            var state = new RuntimeInventoryState(Inv);
            state.itemSlots.Add(new RuntimeItemSlot("s1", Mat, 5));
            mgr.LoadSaveData(new List<RuntimeInventoryState> { state });
        }

        [TearDown]
        public void TearDown()
        {
            CraftingRuntimeManager.Instance.BlueprintValidator = null;
            Object.DestroyImmediate(_host);
            typeof(ToolkitMonoSingleton<InventoryRuntimeManager>).GetField("_instance", Any).SetValue(null, null);   // 编辑模式不调 OnDestroy，单例要手动清
        }

        private static CraftingBlueprint Blueprint(string id)
        {
            var bp = new CraftingBlueprint(id);
            bp.craftInventoryRefs.Add(Inv);
            bp.inputs.Add(new CraftingItemAmount(Mat, 1));
            bp.outputs.Add(new CraftingItemAmount("out_test", 1));
            return bp;
        }

        [Test]
        public void NoValidator_AllAvailable()
        {
            var mgr = CraftingRuntimeManager.Instance;
            var bp = Blueprint("bp_a");
            Assert.IsTrue(mgr.IsBlueprintAvailable(bp));
            Assert.IsFalse(mgr.IsBlueprintAvailable(null), "空蓝图不可用");
            Assert.AreEqual(5, mgr.GetMaxCraftableByMaterials(bp), "材料够做 5 次");
            Assert.IsTrue(mgr.CanCraftOnce(bp));
        }

        [Test]
        public void Validator_RejectedBlueprint_CannotCraft_MaterialsUntouched()
        {
            var mgr = CraftingRuntimeManager.Instance;
            var locked = Blueprint("bp_locked");
            var open = Blueprint("bp_open");
            mgr.BlueprintValidator = bp => bp.id != "bp_locked";
            int crafted = 0;
            void Count(CraftingBlueprint _) => crafted++;
            mgr.OnCrafted += Count;
            try
            {
                Assert.IsFalse(mgr.IsBlueprintAvailable(locked));
                Assert.AreEqual(0, mgr.GetMaxCraftableByMaterials(locked), "不可用的蓝图「可制作」为 0");
                Assert.AreEqual(0, mgr.GetMaxCraftable(locked));
                Assert.IsFalse(mgr.CanCraftOnce(locked));
                Assert.IsFalse(mgr.CraftOnce(locked), "执行制作被拒绝");
                Assert.AreEqual(0, crafted, "没有制作事件");
                Assert.AreEqual(5, InventoryRuntimeManager.Instance.GetTotalCount(Inv, Mat), "材料没扣");

                Assert.IsTrue(mgr.IsBlueprintAvailable(open), "通过校验的照旧");
                Assert.AreEqual(5, mgr.GetMaxCraftableByMaterials(open));
            }
            finally { mgr.OnCrafted -= Count; }
        }
    }
}
