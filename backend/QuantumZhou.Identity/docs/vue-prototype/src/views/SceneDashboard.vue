<template>
  <div class="admin-layout">
    <aside class="sidebar">
      <div class="sidebar-header">
        <div class="sidebar-logo">QZ</div>
        <span class="sidebar-title">Identity Admin</span>
      </div>
      <nav class="sidebar-nav">
        <div class="nav-item active">
          <span style="font-size:16px;flex-shrink:0;width:18px;text-align:center">👤</span>
          <span>User Management</span>
        </div>
        <div class="nav-item">
          <span style="font-size:16px;flex-shrink:0;width:18px;text-align:center">🧩</span>
          <span>App Registration</span>
        </div>
        <div class="nav-item">
          <span style="font-size:16px;flex-shrink:0;width:18px;text-align:center">🔗</span>
          <span>Callback Management</span>
        </div>
        <div class="nav-item">
          <span style="font-size:16px;flex-shrink:0;width:18px;text-align:center">🗝️</span>
          <span>Token Management</span>
        </div>
      </nav>
      <div class="sidebar-footer">
        <div>admin</div>
        <div style="margin-top:4px;opacity:.7">Last sync 14:32:05</div>
      </div>
    </aside>

    <div class="main-content">
      <header class="top-header">
        <div style="display:flex;align-items:center;gap:10px">
          <button class="mobile-toggle">
            <span style="font-size:18px">☰</span>
          </button>
          <span class="header-breadcrumb">User Management</span>
        </div>
        <div class="header-actions">
          <button class="icon-btn">🔄</button>
          <div class="status-badge connected">
            <span class="status-dot"></span>
            admin
          </div>
          <button class="icon-btn" style="color:var(--danger-color)">🚪</button>
        </div>
      </header>

      <main class="content-area">
        <div class="alert alert-warning" style="margin-bottom:16px">
          当前后端尚未配置 <code>AdminWeb:AdminUsernames</code> 白名单，任何有效的密码账号都可以登录管理后台。建议尽快收紧部署配置。
        </div>

        <div class="stats-grid">
          <div class="stat-card">
            <div class="stat-icon blue">👤</div>
            <div class="stat-content">
              <div class="stat-value">42</div>
              <div class="stat-label">Total Users</div>
            </div>
          </div>
          <div class="stat-card">
            <div class="stat-icon green">🔓</div>
            <div class="stat-content">
              <div class="stat-value">38</div>
              <div class="stat-label">Active Users</div>
            </div>
          </div>
          <div class="stat-card">
            <div class="stat-icon orange">🧩</div>
            <div class="stat-content">
              <div class="stat-value">5</div>
              <div class="stat-label">Registered Apps</div>
            </div>
          </div>
          <div class="stat-card">
            <div class="stat-icon purple">🔗</div>
            <div class="stat-content">
              <div class="stat-value">4</div>
              <div class="stat-label">Active Apps</div>
            </div>
          </div>
        </div>

        <div class="split-layout">
          <div class="create-forms-stack">
            <div class="card">
              <div class="card-header">➕ Create User</div>
              <div class="card-body">
                <div class="form-group">
                  <label>Username</label>
                  <div class="input-wrap">
                    <span class="icon">👤</span>
                    <input type="text" placeholder="Enter username">
                  </div>
                </div>
                <div class="form-group">
                  <label>Password</label>
                  <div class="input-wrap">
                    <span class="icon">🔒</span>
                    <input type="password" placeholder="Enter password">
                  </div>
                </div>
                <div class="form-group">
                  <label>Remark</label>
                  <textarea class="input" rows="2" placeholder="Optional remark"></textarea>
                </div>
                <button class="btn btn-primary btn-small">➕ Create User</button>
              </div>
            </div>

            <div class="card">
              <div class="card-header">➕ Create Phone Account</div>
              <div class="card-body">
                <div class="form-group">
                  <label>Phone Number</label>
                  <div class="input-wrap">
                    <span class="icon">📱</span>
                    <input type="text" placeholder="Enter phone number">
                  </div>
                </div>
                <div class="form-group">
                  <label>Remark</label>
                  <textarea class="input" rows="2" placeholder="Optional remark"></textarea>
                </div>
                <button class="btn btn-primary btn-small">➕ Create Phone Account</button>
              </div>
            </div>
          </div>

          <div class="card table-card">
            <div class="card-header">
              <span>User List</span>
              <button class="btn btn-small" style="border:1px solid var(--border-color);background:#fff">🔄 Refresh</button>
            </div>
            <div class="card-body">
              <div class="filter-bar">
                <div class="input-wrap" style="width:180px">
                  <span class="icon">🔍</span>
                  <input type="text" placeholder="Search by username">
                </div>
                <div class="input-wrap" style="width:180px">
                  <span class="icon">🔍</span>
                  <input type="text" placeholder="Search by phone">
                </div>
                <button class="btn btn-primary btn-small">🔍 Search</button>
              </div>

              <table class="data-table">
                <thead>
                  <tr>
                    <th>Username</th>
                    <th>Phone</th>
                    <th>Status</th>
                    <th>Remark</th>
                    <th>Created</th>
                    <th>Actions</th>
                  </tr>
                </thead>
                <tbody>
                  <tr v-for="user in users" :key="user.userId">
                    <td>{{ user.username }}</td>
                    <td>{{ user.phone || '-' }}</td>
                    <td>
                      <span class="tag" :class="user.isActive ? 'tag-success' : 'tag-danger'">
                        {{ user.isActive ? '● Active' : '● Disabled' }}
                      </span>
                    </td>
                    <td>{{ user.remark || '-' }}</td>
                    <td>{{ user.createdAt }}</td>
                    <td>
                      <div class="table-actions">
                        <button class="btn btn-link btn-small">✏️ Remark</button>
                        <button
                          class="btn btn-link btn-small"
                          :class="user.isActive ? 'btn-link-danger' : ''"
                          :style="!user.isActive ? 'color:var(--success-color)' : ''"
                        >
                          {{ user.isActive ? 'Disable' : 'Enable' }}
                        </button>
                      </div>
                    </td>
                  </tr>
                </tbody>
              </table>

              <div class="pagination-bar">
                <button class="page-btn" disabled>‹</button>
                <button class="page-btn active">1</button>
                <button class="page-btn">2</button>
                <button class="page-btn">3</button>
                <button class="page-btn">›</button>
              </div>
            </div>
          </div>
        </div>
      </main>
    </div>
  </div>
</template>

<script setup>
const users = [
  { userId: '1', username: 'alice', phone: '13800138000', isActive: true, remark: 'System admin', createdAt: '2025/4/12 09:30' },
  { userId: '2', username: 'bob', phone: '', isActive: true, remark: 'Developer account', createdAt: '2025/4/10 14:22' },
  { userId: '3', username: 'charlie', phone: '13900139000', isActive: false, remark: 'Temporarily locked', createdAt: '2025/4/8 11:15' },
  { userId: '4', username: 'david', phone: '', isActive: true, remark: 'QA tester', createdAt: '2025/4/5 16:45' },
  { userId: '5', username: 'eve', phone: '13700137000', isActive: true, remark: '', createdAt: '2025/4/1 08:00' },
]
</script>
