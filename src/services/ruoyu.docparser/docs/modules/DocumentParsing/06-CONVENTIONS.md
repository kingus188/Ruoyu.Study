# 06-CONVENTIONS — DocumentParsing 编码约定

## Python 编码规范

- Python 3.11+
- 类型注解：所有公开函数必须有类型注解，使用 Pydantic 模型做数据校验
- 异步：FastAPI 端点使用 async def，CPU 密集型解析操作使用 `asyncio.to_thread` 避免阻塞事件循环
- 日志：使用 Python 标准 `logging` 模块，日志消息用英文
- 错误处理：使用 FastAPI HTTPException，不使用裸 raise

## 命名约定

| 类型 | 风格 | 示例 |
|------|------|------|
| 文件名 | snake_case | `pdf_parser.py` |
| 类名 | PascalCase | `PdfParser`, `ParseService` |
| 函数/方法 | snake_case | `parse_document()`, `upload_images()` |
| 常量 | UPPER_SNAKE_CASE | `MAX_LLM_TIMEOUT`, `DEFAULT_OCR_ENABLED` |
| Pydantic 模型 | PascalCase | `ParseRequest`, `PageResult` |

## 项目结构约定

```
src/
├── app/                    # FastAPI 应用层
│   ├── main.py             # ASGI 入口 + 路由注册
│   ├── config.py           # 环境变量 + 配置
│   └── dependencies.py     # 依赖注入
├── parsers/                # 解析器实现
│   ├── base.py             # 抽象基类
│   ├── pdf_parser.py       # PDF 解析
│   ├── word_parser.py      # Word 解析
│   └── ppt_parser.py       # PPT 解析
├── models/                 # 数据模型
│   └── schemas.py          # Pydantic 模型
├── services/               # 业务编排
│   └── parse_service.py    # 解析编排 + OSS 交互
├── tests/                  # 测试
│   ├── conftest.py
│   ├── data/               # 测试文件
│   └── test_*.py
└── Dockerfile              # 容器构建
```

## 依赖管理

- 使用 `pyproject.toml` + `uv` 或 `pip`
- 依赖锁定：`requirements.txt` 由 `pip freeze` 生成
- 不使用浮动版本号，固定 major.minor.patch

## 环境变量

| 变量 | 说明 | 默认值 |
|------|------|--------|
| `DOCPARSER_PORT` | 服务端口 | 5013 |
| `S3_ENDPOINT` | SeaweedFS S3 端点 | http://seaweedfs:8333 |
| `S3_ACCESS_KEY` | S3 访问密钥 | — |
| `S3_SECRET_KEY` | S3 密钥 | — |
| `S3_BUCKET` | S3 存储桶 | documents |
| `MINERU_DEVICE` | MinerU 运行设备 | cpu |
| `LLM_API_URL` | LLM API 地址（可选） | — |
| `LLM_API_KEY` | LLM API 密钥（可选） | — |
| `LLM_MODEL` | LLM 模型名称（可选） | — |
| `LOG_LEVEL` | 日志级别 | INFO |
