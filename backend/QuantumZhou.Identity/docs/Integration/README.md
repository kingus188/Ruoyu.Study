# 外部系统交互索引

本服务与以下外部系统存在交互：

| 外部系统 | 交互方向 | 功能点 | 详细文档 |
|----------|----------|--------|----------|
| WeChat Open Platform | 出 | 微信登录获取 OpenId | [WeChatLogin/01-FEATURE.md](../modules/Auth/GetToken/01-FEATURE.md) |
| Business Service Callback | 出 | 登录后获取用户角色和权限 | [CallbackPermission/01-FEATURE.md](../modules/Auth/RegisterCallback/01-FEATURE.md) |

> 注：当前 Integration 目录下的功能点与 modules/Auth 下的功能点重叠，因为外部系统交互是认证流程的一部分。详细设计文档请参考 modules/Auth 目录。
