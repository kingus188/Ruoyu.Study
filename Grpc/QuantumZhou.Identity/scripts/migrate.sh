#!/bin/bash
# 数据库迁移脚本

echo "Running EF Core migrations..."
dotnet ef database update --project src/Database
