# 三端数学作业验收账号

> 本文记录 2026-11-19 的历史开通结果。当前 master 的 !333 已退役独立助教门户；现行验收仅使用学生和教师门户。下文助教地址和角色结果不代表当前仍有独立助教端，也不应据此恢复该服务。本文只记录凭据文件位置，密码本身不得进入仓库。

测试环境为 `192.168.31.5`。三端共用密码登录名 **`ruoyu-math-test`**，账号昵称为 **Ruoyu 三端验收**，保留原绑定手机号。合成学生为 **Emenda UI 验收学生 52b010**。教职测试范围是这名学生的数学作业。

## 2026-11-19 开通记录

| 门户 | 已核实的状态 | 登录验收 |
| --- | --- | --- |
| [学生端](https://rytest2.vip.cpolar.cn/) | 已关联上述合成学生 | 密码登录成功，可见该学生，作业审核权限关闭 |
| [教师端](https://rytest2.vip.cpolar.cn/teacher/) | 数学教师 | 密码登录成功，可见该学生，作业审核权限开启 |
| [助教端](https://rytest2.vip.cpolar.cn/assistant/) | 数学助教 | 密码登录成功，可见该学生，作业审核权限开启 |

手机号已被另一个账号用作密码登录名。本次在 SignaCore 测试库为原三端账号新增独立登录名，随后通过三个公网门户的密码登录接口分别验证。测试机运维账号的 `~/docker/ruoyu/test-accounts/three-portal-math-password.json` 保存测试凭据，仅文件所有者可读写。

## 下次测试

有测试机 SSH 权限时，在 Mac 终端运行以下命令可将密码复制到剪贴板，然后粘贴到登录页。

```sh
ssh zhf@192.168.31.5 'jq -jer .accounts.student.secret ~/docker/ruoyu/test-accounts/three-portal-math-password.json' | pbcopy
```

1. 在学生端选择密码登录，进入后选择 **Emenda UI 验收学生 52b010**。
2. 在教师端使用同一组账号和密码登录，核对能看到这名学生的数学作业；不再访问已退役的独立助教端。
3. 从学生端按页序上传[两页验收样本](../../tests/e2e/fixtures/worksheet-review/README.md)。核对第 13 题跨页裁图后，用教师身份确认，再用学生身份订正为 `22 cm`。重新打开这道题，应只看到一条订正记录。重新登录教师身份可查阅同一结果。

在测试机运行 `06-worksheet-review.py` 时，将 `E2E_WORKSHEET_ACCOUNTS_FILE` 指向上述凭据文件。本次验证了登录、学生关联和审核权限；第 3 步的上传、审核及订正属于后续作业验收。
