# 三端数学作业验收账号

> The shared test environment has two active portals, Student and Teacher. Merge request !333 retired the standalone Assistant Portal. The 2026-11-19 account record below preserves the historical three-portal result. Credentials are kept in owner-only files on the test server.

测试环境为 `192.168.31.5`。三端共用密码登录名 **`ruoyu-math-test`**，账号昵称为 **Ruoyu 三端验收**，保留原绑定手机号。合成学生为 **Emenda UI 验收学生 52b010**。教职测试范围是这名学生的数学作业。

## Teacher-only direct sign-in

On 2026-11-23, browser acceptance passed on the shared test server `192.168.31.5`, running Ruoyu.Study `6a8ade68`. The dedicated account `ruoyu-teacher-only-qa` has the `teacher` role, zero linked students, and zero assigned subjects. It uses local account sign-in and has no bound phone number. The credential is stored on the test server at `~/docker/ruoyu/test-accounts/teacher-only-login.json` with owner-only access (`0600`).

1. Open the [student sign-in page](https://rytest2.vip.cpolar.cn/) in a private browser window and sign in once as `ruoyu-teacher-only-qa` using the stored credential.
2. Verify that the browser lands on `/teacher/` and shows the teacher account menu without another sign-in prompt. The menu should have no student-site switch.
3. Verify that no default-site preference was written for this account in local storage. Direct entry follows its teacher access.

## Student and Teacher test account

On 2026-11-23, local account sign-in for `ruoyu-math-test` passed on both active portals at `6a8ade68`. Both logins resolved to the same account and the same synthetic student. Teacher sign-in returned the Mathematics subject and access to worksheet review. Use the stored credential referenced below. SMS sign-in is disabled on both portals.

To retest the default site in a private browser, sign in on [Student](https://rytest2.vip.cpolar.cn/), use the account menu to switch to Teacher, and select the option to make it the default. Sign out of both portals, then sign in again from Student in the same browser window. The browser should open `/teacher/` automatically. Use the account menu's one-time switch back to Student and verify that Teacher remains the saved default. This sequence passed in the browser on `6a8ade68`.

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
