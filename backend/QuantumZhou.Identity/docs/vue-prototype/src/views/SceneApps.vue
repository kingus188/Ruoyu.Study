<template>
  <div class="admin-layout">
    <aside class="sidebar">
      <div class="sidebar-header">
        <div class="sidebar-logo">QZ</div>
        <span class="sidebar-title">Identity Admin</span>
      </div>
      <nav class="sidebar-nav">
        <div class="nav-item">
          <span style="font-size:16px;flex-shrink:0;width:18px;text-align:center">👤</span>
          <span>User Management</span>
        </div>
        <div class="nav-item active">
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
        <div style="margin-top:4px;opacity:.7">Last sync 14:35:12</div>
      </div>
    </aside>

    <div class="main-content">
      <header class="top-header">
        <div style="display:flex;align-items:center;gap:10px">
          <button class="mobile-toggle">
            <span style="font-size:18px">☰</span>
          </button>
          <span class="header-breadcrumb">App Registration</span>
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
          <div class="card">
            <div class="card-header">➕ Create App</div>
            <div class="card-body">
              <div class="form-group">
                <label>App Name</label>
                <div class="input-wrap">
                  <span class="icon">🧩</span>
                  <input type="text" placeholder="Enter app name">
                </div>
              </div>
              <div class="form-group">
                <label>Initial Callback URL</label>
                <div class="input-wrap">
                  <span class="icon">🔗</span>
                  <input type="text" placeholder="Optional">
                </div>
              </div>
              <div class="form-group">
                <label>Callback TTL (seconds)</label>
                <div class="input-wrap">
                  <input type="number" value="3600" style="padding-left:8px">
                </div>
              </div>
              <button class="btn btn-primary btn-small">➕ Create App</button>
            </div>
          </div>

          <div class="card table-card">
            <div class="card-header">
              <span>App List</span>
              <button class="btn btn-small" style="border:1px solid var(--border-color);background:#fff">🔄 Refresh</button>
            </div>
            <div class="card-body">
              <table class="data-table">
                <thead>
                  <tr>
                    <th>App Name</th>
                    <th>AppId</th>
                    <th>Callback URL</th>
                    <th>Status</th>
                    <th>Callback Expires</th>
                    <th>Actions</th>
                  </tr>
                </thead>
                <tbody>
                  <tr v-for="app in apps" :key="app.appId">
                    <td>{{ app.appName }}</td>
                    <td>{{ app.appId }}</td>
                    <td>{{ app.callbackUrl || '-' }}</td>
                    <td>
                      <span class="tag" :class="app.isActive ? 'tag-success' : 'tag-danger'">
                        {{ app.isActive ? 'Active' : 'Disabled' }}
                      </span>
                    </td>
                    <td>{{ app.callbackExpiresAt }}</td>
                    <td>
                      <div class="table-actions">
                        <button class="btn btn-link btn-small">⚙️ Configure</button>
                        <button class="btn btn-link btn-link-warning btn-small">Reset</button>
                        <button class="btn btn-link btn-link-danger btn-small">🗑️</button>
                      </div>
                    </td>
                  </tr>
                </tbody>
              </table>
            </div>
          </div>
        </div>
      </main>
    </div>
  </div>
</template>

<script setup>
const apps = [
  { appId: 'a1b2c3d4e5f6789012345678', appName: 'CRM System', callbackUrl: 'https://crm.example.com/auth/callback', isActive: true, callbackExpiresAt: '2025/5/2 14:35' },
  { appId: 'b2c3d4e5f6a7890123456789', appName: 'ERP Portal', callbackUrl: 'https://erp.example.com/api/callback', isActive: true, callbackExpiresAt: '2025/5/1 10:00' },
  { appId: 'c3d4e5f6a7b8901234567890', appName: 'Mobile App', callbackUrl: '', isActive: false, callbackExpiresAt: '-' },
  { appId: 'd4e5f6a7b8c9012345678901', appName: 'BI Dashboard', callbackUrl: 'https://bi.example.com/webhook', isActive: true, callbackExpiresAt: '2025/5/3 08:00' },
]
</script>
