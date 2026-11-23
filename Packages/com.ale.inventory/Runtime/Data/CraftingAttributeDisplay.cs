using System;
using Ale.Toolkit.Runtime;

namespace Ale.Inventory.Runtime
{
    /// <summary>
    /// 蓝图 UI 设置中的「属性字段显示」配置项：在蓝图条目/详情上显示主产出道具的某个属性值，
    /// 形如「Label 属性值」（例如「等级 5」「价值 120」）。
    /// </summary>
    [Serializable]
    public class CraftingAttributeDisplay
    {
        /// <summary>显示在 UI 上的标签名称（如「等级」「价值」）。</summary>
        public string label;

        /// <summary>可本地化的标签名（可选）；非空时优先于 <see cref="label"/>，见 <see cref="ResolveLabel"/>。</summary>
        public TextValue labelText = new TextValue();

        /// <summary>标签显示名：<see cref="labelText"/>（当前语言）→ <see cref="label"/>。</summary>
        public string ResolveLabel()
        {
            string text = labelText != null ? labelText.ResolveText() : null;
            return string.IsNullOrEmpty(text) ? label : text;
        }

        /// <summary>关联的属性字段 ID（道具系统中道具模板/功能标签定义的属性字段）。</summary>
        public string attrId;

        public CraftingAttributeDisplay()
        {
        }

        public CraftingAttributeDisplay(string label, string attrId)
        {
            this.label  = label;
            this.attrId = attrId;
        }

        /// <summary>深拷贝。</summary>
        public CraftingAttributeDisplay Clone() => new CraftingAttributeDisplay(label, attrId) { labelText = labelText?.Clone() ?? new TextValue() };
    }
}
