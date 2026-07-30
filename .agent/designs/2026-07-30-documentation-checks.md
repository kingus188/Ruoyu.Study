# 文档治理自动检查设计

- **状态**：已实施
- **日期**：2026-07-30
- **范围**：Markdown 链接、项目文档入口、Context/ADR、待决事项与历史六件套基线

## 1. 目标

阶段五把已经确定的文档治理规则转换为快速、可重复、无第三方依赖的自动检查，并在代码编译前失败。

检查必须同时满足：

- 新问题立即失败；
- 尚未迁移的历史问题不阻塞所有开发；
- 历史问题减少后必须同步收紧基线，不能被重新引入；
- Windows、macOS、Linux 使用同一实现。

## 2. 执行入口

新增：

```text
tests/documentation/check_docs.py
tests/documentation/test_check_docs.py
tests/documentation/baseline.json
tests/documentation/README.md
```

使用 Python 3 标准库，不新增包依赖。

```bash
python3 tests/documentation/check_docs.py
python3 -m unittest tests.documentation.test_check_docs
```

`tests/integration/scripts/pre-commit.sh` 在编译前增加“阶段 0：文档治理检查”，并提供 `--docs-only` 快速入口。

## 3. 检查项

### 3.1 Markdown 相对链接

- 扫描 Git 管理和未忽略的新 Markdown 文件；
- 校验相对文件、目录和图片目标；
- 跳过 fenced code block、外部 URI、纯锚点和站点根路径；
- 当前只校验目标存在性，不校验标题锚点；
- 路径按 Git 的大小写精确匹配，避免 Windows 本地通过、Linux CI 失败。

### 3.2 项目结构

- `PROJECT.md` 声明的微服务数量必须等于“核心微服务”表行数；
- 声明的 BFF 数量必须等于“BFF 门户服务”表行数；
- 表内项目路径必须存在；
- 核心微服务、BFF 门户和 `src/ruoyu.common` 必须存在 `docs/README.md`；
- foundation 工具服务不强制使用业务项目文档结构。

### 3.3 Context 与 ADR

- `CONTEXT-MAP.md` 必须存在；
- 其中的相对链接必须有效；
- 每个 `adr` 目录内四位 ADR 编号不得重复。

### 3.4 待决事项

- 仓库中不得重新出现 `HumanReview.md`；
- `docs/pending-decisions.md` 存在时至少包含一个 `PD-NNN` 项；
- 每个待决项必须有状态，且当前只接受 `待决定`。

### 3.5 历史六件套

识别以下历史文件名：

- `01-FEATURE.md`
- `02-SPEC.md`
- `03-DESIGN.md`
- `04-TASKS.md`
- `05-TESTS.md`
- `06-CONVENTIONS.md`

`baseline.json` 为每个现存历史目录记录六位文件位图。当前目录与基线必须精确一致：

- 出现新目录或新增历史文件时失败；
- 删除或迁移历史文件但未收紧基线时失败；
- 更新基线后，被删除的六件套不能再次出现。

## 4. 历史链接基线

仓库已有的失效相对链接按 `source + target` 记录在 `baseline.json`。检查结果与基线必须精确一致：

- 新失效链接失败；
- 修复链接但未删除基线项也失败；
- 基线只记录已确认的历史债务，不屏蔽新文件中的任意错误。

基线更新命令只负责根据当前扫描结果输出新内容；执行者必须先审查差异，不能用它绕过失败。

## 5. 输出与退出码

- 每项输出稳定的问题代码、仓库相对路径和可执行修复提示；
- 无问题时输出扫描文件数、历史基线数量和各检查项摘要；
- 任一非基线问题或基线漂移返回退出码 1；
- 命令参数、基线格式或仓库读取失败返回退出码 2。

## 6. 测试策略

单元测试使用临时仓库夹具覆盖：

- 有效与失效相对链接；
- fenced code 与外部链接跳过；
- 历史链接基线匹配、出现新问题和基线过期；
- 历史六件套基线匹配、新增与删除；
- PROJECT 数量和文档入口；
- Context 链接；
- ADR 重号；
- pending decision 和 `HumanReview.md`。

仓库验收同时运行 checker 本身和单元测试。

## 7. 非目标

- 不在本阶段批量修复全部历史失效链接；
- 不解析或验证外部网站可用性；
- 不校验 Markdown 标题锚点；
- 不替代业务构建、单元测试、Docker 或 E2E；
- 不自动修改业务文档或六件套内容。

## 8. 实施结果

- 全仓扫描 923 个 Markdown 文件；
- 精确锁定 97 组历史失效链接；
- 精确锁定 101 个历史六件套目录、590 个六件套文件；
- checker 的 8 个正反向单元测试通过；
- Python 3.8 语法兼容检查通过；
- `pre-commit.sh --docs-only` 通过，阶段 0 在任何编译和服务启动之前执行。
