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
        <div class="nav-item">
          <span style="font-size:16px;flex-shrink:0;width:18px;text-align:center">🧩</span>
          <span>App Registration</span>
        </div>
        <div class="nav-item active">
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
        <div style="margin-top:4px;opacity:.7">Last sync 14:38:22</div>
      </div>
    </aside>

    <div class="main-content">
      <header class="top-header">
        <div style="display:flex;align-items:center;gap:10px">
          <button class="mobile-toggle">
            <span style="font-size:18px">☰</span>
          </button>
          <span class="header-breadcrumb">Callback Management</span>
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

        <div class="card">
          <div class="card-header">
            <span>🔗 Callback Configuration</span>
            <button class="btn btn-small" style="border:1px solid var(--border-color);background:#fff">🔄 Refresh Apps</button>
          </div>
          <div class="card-body">
            <div class="callback-grid">
              <div class="form-group">
                <label>Select App</label>
                <div class="select-wrap">
                  <select>
                    <option>CRM System (a1b2c3d4...)</option>
                    <option>ERP Portal (b2c3d4e5...)</option>
                    <option>Mobile App (c3d4e5f6...)</option>
                    <option>BI Dashboard (d4e5f6a7...)</option>
                  </select>
                </div>
              </div>
              <div class="form-group">
                <label>Callback URL</label>
                <div class="input-wrap">
                  <span class="icon">🔗</span>
                  <input type="text" value="https://crm.example.com/auth/callback" placeholder="Leave empty to clear callback config">
                </div>
              </div>
              <div class="form-group">
                <label>TTL (seconds)</label>
                <div class="input-wrap">
                  <input type="number" value="3600" style="padding-left:8px">
                </div>
              </div>
              <div class="form-group">
                <label>App Status</label>
                <div class="switch-wrap">
                  <label class="switch">
                    <input type="checkbox" checked>
                    <span class="slider"></span>
                  </label>
                  <span>Active</span>
                </div>
              </div>
            </div>

            <div class="alert alert-info" style="margin-top:12px">
              <strong>Selected: CRM System</strong><br>
              Current callback: https://crm.example.com/auth/callback, expires: 2025/5/2 14:35
            </div>

            <div class="callback-actions">
              <button class="btn btn-primary btn-small">⚙️ Save Callback Config</button>
            </div>
          </div>
        </div>
      </main>
    </div>
  </div>
</template>
