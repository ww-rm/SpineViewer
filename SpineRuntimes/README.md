# SpineRuntimes

该目录下存放官方 [EsotericSoftware/spine-runtimes](https://github.com/EsotericSoftware/spine-runtimes) 不同版本的 csharp 运行时库.

不同版本为适配本项目或者使用过程中发现问题后可能存在一定程度修改, 不与官方代码完全一致.

## 修订记录

- 所有的 `SkeletonBinary.ReadAttachment` 增加 `endSlot` 取值为 `-1` 的异常情况处理.
- 所有的 `MathUtils` 进行局部优化.
- 修复所有版本中 `Skeleton.GetBounds` 遍历 `vertices` 数组时由于可能存在问题的奇数长度顶点数组导致的数组越界问题.
- 老版本补充了一些基本接口实现 (Backward Compatibility).
- 4.3 版本补充了一些兼容旧版本的接口实现