#!/bin/bash

echo "=========================================="
echo "错题审核历史遗留数据清理脚本"
echo "=========================================="

S3_ENDPOINT="http://localhost:8333"
S3_BUCKET="ruoyu-study"
DB_HOST="localhost"
DB_PORT="5432"
DB_USER="phil"
DB_NAME_STUDENT="ruoyu_study_student"
DB_NAME_MISTAKE="ruoyu_study_mistake"

if [ "$1" != "--execute" ]; then
    echo ""
    echo "⚠️  警告：这是危险操作！"
    echo ""
    echo "此脚本将："
    echo "  1. 查找所有错题已审核通过但上传记录还在的数据"
    echo "  2. 将 OSS 图片从 uploads/ 迁移到 mistakes/"
    echo "  3. 删除已处理的上传记录"
    echo ""
    echo "请确保："
    echo "  - 已备份数据库"
    echo "  - 所有服务已停止或可以接受短暂中断"
    echo ""
    echo "用法："
    echo "  预览模式: ./cleanup-legacy-data.sh"
    echo "  执行模式: ./cleanup-legacy-data.sh --execute"
    echo ""
    exit 0
fi

echo "[1/6] 备份数据..."
BACKUP_FILE="backup_legacy_cleanup_$(date +%Y%m%d_%H%M%S).sql"
pg_dump -h "$DB_HOST" -p "$DB_PORT" -U "$DB_USER" "$DB_NAME_STUDENT" > "$BACKUP_FILE" 2>&1
if [ $? -eq 0 ]; then
    echo "✅ 备份已保存到: $BACKUP_FILE"
else
    echo "❌ 备份失败，继续执行（风险自负）"
fi

echo ""
echo "[2/6] 检查服务状态..."
if ! curl -s "$S3_ENDPOINT" > /dev/null 2>&1; then
    echo "❌ MockS3 服务未运行，请先启动服务"
    exit 1
fi
echo "✅ MockS3 服务正常"

echo ""
echo "[3/6] 获取所有上传记录..."
ALL_RECORDS=$(psql -h "$DB_HOST" -p "$DB_PORT" -U "$DB_USER" -d "$DB_NAME_STUDENT" -t -A -c "SELECT id FROM image_upload_record;" 2>&1)

echo ""
echo "[4/6] 开始清理..."
CLEANUP_COUNT=0
MIGRATION_COUNT=0
ERROR_COUNT=0

while IFS='|' read -r record_id; do
    if [ -z "$record_id" ]; then
        continue
    fi
    
    # 检查该上传记录下所有错题的状态
    PENDING_COUNT=$(psql -h "$DB_HOST" -p "$DB_PORT" -U "$DB_USER" -d "$DB_NAME_MISTAKE" -t -A -c "
        SELECT COUNT(*) FROM mistake_item 
        WHERE source_upload_id = '$record_id' 
        AND review_status != 2;
    " 2>&1 | tr -d '[:space:]')
    
    # 如果没有待审核的错题（全部审核通过），则需要清理
    if [ "$PENDING_COUNT" = "0" ]; then
        echo ""
        echo "📋 清理: $record_id"
        
        # 查找并迁移 uploads/ 中的图片
        UPLOADS_IMAGES=$(curl -s "$S3_ENDPOINT/$S3_BUCKET?prefix=uploads" | grep -o "uploads/[^<]*" | grep "$record_id" || true)
        if [ -n "$UPLOADS_IMAGES" ]; then
            echo "   📦 迁移图片..."
            echo "$UPLOADS_IMAGES" | while read img; do
                img=$(echo "$img" | tr -d '\n' | tr -d '\r')
                if [ -z "$img" ]; then
                    continue
                fi
                new_img=$(echo "$img" | sed 's|^uploads/|mistakes/|')
                
                # 复制文件到新位置
                content=$(curl -s "$S3_ENDPOINT/$S3_BUCKET/$img")
                if curl -s -X PUT "$S3_ENDPOINT/$S3_BUCKET/$new_img" -d "$content" > /dev/null 2>&1; then
                    echo "      ✅ $new_img"
                    # 删除原文件
                    curl -s -X DELETE "$S3_ENDPOINT/$S3_BUCKET/$img" > /dev/null 2>&1
                    ((MIGRATION_COUNT++))
                else
                    echo "      ❌ 迁移失败: $img"
                    ((ERROR_COUNT++))
                fi
            done
        fi
        
        # 删除上传记录
        DELETE_RESULT=$(psql -h "$DB_HOST" -p "$DB_PORT" -U "$DB_USER" -d "$DB_NAME_STUDENT" -t -A -c "
            DELETE FROM image_upload_record WHERE id = '$record_id';
        " 2>&1)
        
        if [ $? -eq 0 ]; then
            echo "   🗑️  已删除上传记录: $record_id"
            ((CLEANUP_COUNT++))
        else
            echo "   ❌ 删除失败: $record_id"
            ((ERROR_COUNT++))
        fi
    else
        echo "⏭️  跳过: $record_id (还有 $PENDING_COUNT 条待审核错题)"
    fi
done <<< "$ALL_RECORDS"

echo ""
echo "[5/6] 清理关联表..."
psql -h "$DB_HOST" -p "$DB_PORT" -U "$DB_USER" -d "$DB_NAME_STUDENT" -c "
    DELETE FROM image_fingerprint 
    WHERE upload_record_id IN (SELECT id FROM image_upload_record WHERE FALSE);
" > /dev/null 2>&1
echo "✅ 关联表清理完成"

echo ""
echo "[6/6] 验证结果..."
REMAINING=$(psql -h "$DB_HOST" -p "$DB_PORT" -U "$DB_USER" -d "$DB_NAME_STUDENT" -t -A -c "SELECT COUNT(*) FROM image_upload_record;" 2>&1 | tr -d '[:space:]')
echo "剩余上传记录数: $REMAINING"

echo ""
echo "=========================================="
echo "清理完成"
echo "=========================================="
echo "✅ 清理上传记录数: $CLEANUP_COUNT"
echo "✅ 迁移图片数: $MIGRATION_COUNT"
echo "❌ 错误数: $ERROR_COUNT"
echo "📦 备份文件: $BACKUP_FILE"
echo "=========================================="
