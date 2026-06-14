#!/bin/bash

echo "=========================================="
echo "错题审核历史遗留数据清理脚本"
echo "=========================================="
echo ""
echo "功能：清理已审核通过但上传记录未删除的遗留数据"
echo "      1. 查找所有错题已审核通过但上传记录还在的数据"
echo "      2. 将 OSS 图片从 uploads/ 迁移到 mistakes/"
echo "      3. 删除已处理的上传记录"
echo ""

S3_ENDPOINT="http://localhost:8333"
S3_BUCKET="ruoyu-study"
DB_HOST="localhost"
DB_PORT="5432"
DB_USER="phil"
DB_NAME_STUDENT="ruoyu_study_student"
DB_NAME_MISTAKE="ruoyu_study_mistake"

echo "[1/5] 检查服务状态..."
if ! curl -s "$S3_ENDPOINT" > /dev/null 2>&1; then
    echo "❌ MockS3 服务未运行，请先启动服务"
    exit 1
fi
echo "✅ MockS3 服务正常"

echo ""
echo "[2/5] 查找需要清理的上传记录..."
QUERY="
SELECT 
    ur.id as upload_record_id,
    ur.student_id,
    ur.status as record_status,
    mi.review_status,
    COUNT(mi.id) as mistake_count
FROM image_upload_record ur
LEFT JOIN mistake_item mi ON mi.source_upload_id = ur.id
GROUP BY ur.id, ur.student_id, ur.status, mi.review_status
HAVING ur.id IN (
    SELECT DISTINCT source_upload_id 
    FROM mistake_item 
    WHERE source_upload_id IS NOT NULL
)
ORDER BY ur.id;
"

RECORDS=$(psql -h "$DB_HOST" -p "$DB_PORT" -U "$DB_USER" -d "$DB_NAME_STUDENT" -t -A -c "$QUERY" 2>&1)
echo "$RECORDS"

echo ""
echo "[3/5] 分析数据..."
TOTAL_RECORDS=$(echo "$RECORDS" | grep -c "^[a-z0-9-]*|" || echo "0")
echo "找到 $TOTAL_RECORDS 条上传记录"

echo ""
echo "[4/5] 执行清理（预览模式 - 只显示不实际执行）..."
echo "=========================================="
echo "⚠️  以下为预览，实际执行请运行: ./cleanup-legacy-data.sh --execute"
echo "=========================================="

# 获取所有上传记录
ALL_RECORDS=$(psql -h "$DB_HOST" -p "$DB_PORT" -U "$DB_USER" -d "$DB_NAME_STUDENT" -t -A -c "SELECT id FROM image_upload_record;" 2>&1)

CLEANUP_COUNT=0
MIGRATION_COUNT=0

while IFS='|' read -r record_id student_id record_status; do
    if [ -z "$record_id" ]; then
        continue
    fi
    
    # 检查该上传记录下所有错题的状态
    MISTAKE_STATUS=$(psql -h "$DB_HOST" -p "$DB_PORT" -U "$DB_USER" -d "$DB_NAME_MISTAKE" -t -A -c "
        SELECT COUNT(*) FROM mistake_item 
        WHERE source_upload_id = '$record_id' 
        AND review_status != 2;
    " 2>&1)
    
    # 如果没有待审核的错题（全部审核通过），则需要清理
    if [ "$MISTAKE_STATUS" = "0" ]; then
        echo ""
        echo "📋 需要清理: $record_id"
        echo "   学生: $student_id"
        echo "   状态: 上传记录=$record_status, 错题=全部已审核"
        
        # 查找需要迁移的图片
        echo "   查找 uploads/ 中的图片..."
        UPLOADS_IMAGES=$(curl -s "$S3_ENDPOINT/$S3_BUCKET?prefix=uploads" | grep -o "uploads/[^<]*\.jpg" | grep "$record_id" || true)
        if [ -n "$UPLOADS_IMAGES" ]; then
            echo "   📦 需要迁移到 mistakes/:"
            echo "$UPLOADS_IMAGES" | while read img; do
                new_img=$(echo "$img" | sed 's|^uploads/|mistakes/|')
                echo "      $img → $new_img"
            done
            ((MIGRATION_COUNT++))
        else
            echo "   ℹ️  没有需要迁移的图片"
        fi
        
        echo "   🗑️  将删除上传记录: $record_id"
        ((CLEANUP_COUNT++))
    else
        echo ""
        echo "⏭️  跳过: $record_id (还有 $MISTAKE_STATUS 条待审核错题)"
    fi
done <<< "$ALL_RECORDS"

echo ""
echo "[5/5] 清理摘要（预览）"
echo "=========================================="
echo "需要清理的上传记录: $CLEANUP_COUNT"
echo "需要迁移的图片组数: $MIGRATION_COUNT"
echo "=========================================="
echo ""
echo "如需执行清理，请运行: ./cleanup-legacy-data.sh --execute"
