using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Spine.Utils
{
    public static class AtlasHelper
    {
        /// <summary>
        /// 提取 atlas 文件里的所有的 page 名称 (xxx.png)
        /// </summary>
        public static List<string> GetPageNames(string atlasPath)
        {
            var pageNames = new List<string>();
            bool expectPage = true;

            foreach (string line in File.ReadLines(atlasPath))
            {
                string entry = line.Trim();

                // 空行进入下一个 page
                if (entry.Length == 0)
                {
                    expectPage = true;
                    continue;
                }

                // 包含冒号的行都是 page 属性, 跳过
                if (entry.Contains(':'))
                    continue;

                // 如果
                if (expectPage)
                {
                    pageNames.Add(line);
                    expectPage = false;
                }
            }

            return pageNames;
        }
    }
}
