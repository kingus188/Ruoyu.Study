<template>
  <div class="dialogs-showcase">
    <h1 style="margin:0 0 8px;font-size:22px">弹窗场景合集</h1>
    <p style="color:var(--text-secondary);margin:0 0 32px;font-size:14px">以下展示系统中可能出现的各类弹窗和对话框</p>

    <div class="dialog-preview">
      <h3 style="margin:0 0 8px;font-size:15px">1. AppSecret 展示弹窗</h3>
      <p style="color:var(--text-secondary);font-size:13px;margin:0 0 16px">创建应用或重置 Secret 后显示，提示用户立即保存，仅显示一次</p>
      <div class="dialog-container">
        <div class="dialog-overlay" style="position:absolute">
          <div class="dialog">
            <div class="dialog-header">App Created Successfully</div>
            <div class="dialog-body">
              <div class="alert alert-warning" style="margin-bottom:12px">
                AppSecret is shown only once. Please copy and save it in a secure location.
              </div>
              <code class="secret-text">a1b2c3d4e5f6g7h8i9j0k1l2m3n4o5p6q7r8s9t0u1v2w3x4y5z6</code>
            </div>
            <div class="dialog-footer">
              <button class="btn btn-primary btn-small">📋 Copy Secret</button>
              <button class="btn btn-small" style="border:1px solid var(--border-color);background:#fff">Close</button>
            </div>
          </div>
        </div>
      </div>
    </div>

    <div class="dialog-preview">
      <h3 style="margin:0 0 8px;font-size:15px">2. 确认操作弹窗</h3>
      <p style="color:var(--text-secondary);font-size:13px;margin:0 0 16px">禁用用户、删除应用、重置 Secret 等敏感操作前的二次确认</p>
      <div class="dialog-container">
        <div class="dialog-overlay" style="position:absolute">
          <div class="dialog" style="width:400px">
            <div class="dialog-header">Confirm Action</div>
            <div class="dialog-body">
              <p style="margin:0">Are you sure you want to disable user "alice"?</p>
            </div>
            <div class="dialog-footer">
              <button class="btn btn-small" style="border:1px solid var(--border-color);background:#fff">Cancel</button>
              <button class="btn btn-danger btn-small">Confirm</button>
            </div>
          </div>
        </div>
      </div>
    </div>

    <div class="dialog-preview">
      <h3 style="margin:0 0 8px;font-size:15px">3. 编辑备注弹窗</h3>
      <p style="color:var(--text-secondary);font-size:13px;margin:0 0 16px">点击用户列表中的 "Remark" 按钮后弹出，用于修改用户备注信息</p>
      <div class="dialog-container">
        <div class="dialog-overlay" style="position:absolute">
          <div class="dialog" style="width:420px">
            <div class="dialog-header">Update Remark</div>
            <div class="dialog-body">
              <div class="form-group">
                <label>Enter new remark</label>
                <textarea class="input" rows="3">System admin</textarea>
              </div>
            </div>
            <div class="dialog-footer">
              <button class="btn btn-small" style="border:1px solid var(--border-color);background:#fff">Cancel</button>
              <button class="btn btn-primary btn-small">Save</button>
            </div>
          </div>
        </div>
      </div>
    </div>

    <div class="dialog-preview">
      <h3 style="margin:0 0 8px;font-size:15px">4. 删除应用确认弹窗</h3>
      <p style="color:var(--text-secondary);font-size:13px;margin:0 0 16px">删除应用是不可逆操作，弹窗中会强调风险</p>
      <div class="dialog-container">
        <div class="dialog-overlay" style="position:absolute">
          <div class="dialog" style="width:440px">
            <div class="dialog-header">Delete App</div>
            <div class="dialog-body">
              <p style="margin:0">Are you sure you want to delete app "Mobile App" (c3d4e5f6a7b8901234567890)? <strong>This action cannot be undone.</strong></p>
            </div>
            <div class="dialog-footer">
              <button class="btn btn-small" style="border:1px solid var(--border-color);background:#fff">Cancel</button>
              <button class="btn btn-danger btn-small">Delete</button>
            </div>
          </div>
        </div>
      </div>
    </div>

    <div class="dialog-preview">
      <h3 style="margin:0 0 8px;font-size:15px">5. 重置 Secret 确认弹窗</h3>
      <p style="color:var(--text-secondary);font-size:13px;margin:0 0 16px">重置后当前 Secret 立即失效，需要再次展示新的 Secret</p>
      <div class="dialog-container">
        <div class="dialog-overlay" style="position:absolute">
          <div class="dialog" style="width:460px">
            <div class="dialog-header">Reset AppSecret</div>
            <div class="dialog-body">
              <p style="margin:0">Are you sure you want to reset the secret for "CRM System" (a1b2c3d4...)? The current secret will become invalid immediately.</p>
            </div>
            <div class="dialog-footer">
              <button class="btn btn-small" style="border:1px solid var(--border-color);background:#fff">Cancel</button>
              <button class="btn btn-danger btn-small">Reset</button>
            </div>
          </div>
        </div>
      </div>
    </div>
  </div>
</template>

<style scoped>
.dialogs-showcase {
  padding: 40px;
  max-width: 1200px;
  margin: 0 auto;
}

.dialog-preview {
  margin-bottom: 40px;
}

.dialog-container {
  position: relative;
  height: 280px;
  background: #f0f2f5;
  border-radius: 8px;
  overflow: hidden;
  display: flex;
  align-items: center;
  justify-content: center;
}
</style>
