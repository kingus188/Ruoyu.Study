---
status: accepted
date: 2026-08-05
---

# 将 Vocabulary Catalog 迁出为 Lexarbor

## Context

Vocabulary 服务已完成 SQLite 单机存储、自托管管理前端、内置启动词书和外部身份认证解耦，不再编译依赖 Ruoyu.Study 的共享项目。它的目标也从平台内部微服务变为可独立部署和复用的通用开源产品。

## Decision

- 使用保留 Vocabulary 子树提交历史的方式迁移到 [philfanzhou/Lexarbor](https://github.com/philfanzhou/Lexarbor)。
- Lexarbor 采用 MIT License，并独立维护源码、文档、CI、Docker 构建、部署配置和数据主责。
- Ruoyu.Study 删除 `src/services/ruoyu.vocabulary`、专属构建脚本、部署步骤、集成测试目标和 Vocabulary Catalog 上下文入口。
- Ruoyu.Study 当前没有 Lexarbor 的已实施运行时调用，因此不保留服务发现、端口或数据库主责记录。
- 原 PD-016 随产品迁移为 Lexarbor `PD-001`，不再属于本仓库待决事项。

## Consequences

- Ruoyu.Study 的构建、部署与测试不再包含 Vocabulary。
- Lexarbor 的 API、SQLite 数据和后续词典许可决策由独立仓库负责。
- 历史实施计划和设计稿保留原路径描述，但必须标明项目已迁出，不能作为当前运行手册使用。
