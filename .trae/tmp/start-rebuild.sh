#!/bin/bash
# 忽略 SIGHUP（SSH 断开时发送）
trap '' SIGHUP
trap '' SIGTERM
cd /mnt/data1/Ruoyu.Study
bash docs/deploy-test/scripts/rebuild-and-test.sh
