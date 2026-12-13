using System.Text.RegularExpressions;
using Ale.Inventory.Runtime;
using Ale.Inventory.Runtime.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Arrangement = Ale.Inventory.Runtime.UI.UiwEquipmentSlotList.AutoArrangement;

namespace Ale.Inventory.Tests
{
    /// <summary>槽位列表自动模式的排列方向：四个方向对应的布局组类型与反向开关；换布局组时设置照搬；父节点没有横向 / 纵向布局组时不处理。</summary>
    public class UiwEquipmentSlotListTests
    {
        private GameObject _go;
        private GameObject _container;
        private UiwEquipmentSlotList _list;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("list", typeof(RectTransform));
            _container = new GameObject("SlotContainer", typeof(RectTransform));
            _container.transform.SetParent(_go.transform, false);
            _list = _go.AddComponent<UiwEquipmentSlotList>();
            _list.slotContainer = _container.transform;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_go);

        // 槽位列表里没有装备槽：只看绑定后父节点上的布局组。
        private HorizontalOrVerticalLayoutGroup Bind(Arrangement arrangement)
        {
            _list.autoArrangement = arrangement;
            _list.Bind("group", new EquipmentSlotList("list"));
            return _container.GetComponent<HorizontalOrVerticalLayoutGroup>();
        }

        private static void AssertSettingsKept(HorizontalOrVerticalLayoutGroup g)
        {
            Assert.AreEqual(6f, g.spacing);
            Assert.AreEqual(1, g.padding.left);
            Assert.AreEqual(4, g.padding.bottom);
            Assert.AreEqual(TextAnchor.MiddleLeft, g.childAlignment);
            Assert.IsFalse(g.childControlWidth);
            Assert.IsTrue(g.childControlHeight);
            Assert.IsTrue(g.childScaleWidth);
            Assert.IsFalse(g.childScaleHeight);
            Assert.IsFalse(g.childForceExpandWidth);
            Assert.IsTrue(g.childForceExpandHeight);
        }

        [Test]
        public void Arrangement_SetsLayoutGroupAxisAndReverse()
        {
            var h = _container.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 6f;
            h.padding = new RectOffset(1, 2, 3, 4);
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = false; h.childControlHeight = true;
            h.childScaleWidth = true; h.childScaleHeight = false;
            h.childForceExpandWidth = false; h.childForceExpandHeight = true;

            var g = Bind(Arrangement.LeftToRight);
            Assert.AreSame(h, g, "横向不换组件");
            Assert.IsFalse(g.reverseArrangement);

            g = Bind(Arrangement.RightToLeft);
            Assert.AreSame(h, g, "横向不换组件");
            Assert.IsTrue(g.reverseArrangement);

            g = Bind(Arrangement.TopToBottom);
            Assert.IsInstanceOf<VerticalLayoutGroup>(g);
            Assert.IsFalse(g.reverseArrangement);
            AssertSettingsKept(g);

            var v = g;
            g = Bind(Arrangement.BottomToTop);
            Assert.AreSame(v, g, "纵向不换组件");
            Assert.IsTrue(g.reverseArrangement);

            g = Bind(Arrangement.LeftToRight);
            Assert.IsInstanceOf<HorizontalLayoutGroup>(g);
            Assert.IsFalse(g.reverseArrangement);
            AssertSettingsKept(g);
            Assert.AreEqual(1, _container.GetComponents<LayoutGroup>().Length);
        }

        [Test]
        public void ContainerWithoutLinearLayoutGroup_IsLeftAlone()
        {
            var grid = _container.AddComponent<GridLayoutGroup>();

            Assert.IsNull(Bind(Arrangement.LeftToRight), "默认方向不处理、不警告");

            LogAssert.Expect(LogType.Warning, new Regex("排列方向"));
            Assert.IsNull(Bind(Arrangement.TopToBottom));
            Assert.AreSame(grid, _container.GetComponent<LayoutGroup>());
        }
    }
}
