# 数据库文档

## 声明

**本服务（User Portal）不拥有任何数据库。**

User Portal 是一个纯 BFF（Backend for Frontend）服务，不包含 DbContext、Entity 类或数据库迁移。所有数据持久化由下游微服务负责：

| 下游服务 | 数据主责 | 对应数据库 |
|----------|----------|-----------|
| Identity Service | 用户账户、认证信息 | 由 Identity Service 管理 |
| Student Service | 学生档案、上传记录 | 由 Student Service 管理 |
| Mistake Service | 错题数据 | 由 Mistake Service 管理 |

如需查看数据库结构，请参阅各下游服务的文档。

## 与 DataOwnership.md 的关系

本目录声明"不拥有数据库"这一事实。[overview/DataOwnership.md](../overview/DataOwnership.md) 则从服务视角说明数据主责、引用边界和双写禁区。两者互补，不重复。

## 本目录角色

本目录仅作为占位，明确声明 User Portal 不持有数据。`tables/` 目录为空。

## 迁移历史

本服务无迁移记录。

## 已移除的表

无（本服务从未拥有数据表）。
