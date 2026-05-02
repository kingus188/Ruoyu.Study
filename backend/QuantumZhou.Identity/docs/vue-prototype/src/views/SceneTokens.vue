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
        <div class="nav-item">
          <span style="font-size:16px;flex-shrink:0;width:18px;text-align:center">🔗</span>
          <span>Callback Management</span>
        </div>
        <div class="nav-item active">
          <span style="font-size:16px;flex-shrink:0;width:18px;text-align:center">🗝️</span>
          <span>Token Management</span>
        </div>
      </nav>
      <div class="sidebar-footer">
        <div>admin</div>
        <div style="margin-top:4px;opacity:.7">Last sync 14:40:05</div>
      </div>
    </aside>

    <div class="main-content">
      <header class="top-header">
        <div style="display:flex;align-items:center;gap:10px">
          <button class="mobile-toggle">
            <span style="font-size:18px">☰</span>
          </button>
          <span class="header-breadcrumb">Token Management</span>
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

        <div class="card token-panel">
          <div class="card-header">🗝️ Revoke Refresh Token</div>
          <div class="card-body">
            <div class="alert alert-warning" style="margin-bottom:16px">
              <strong>Security Warning</strong><br>
              Revoking a refresh token will immediately invalidate it. The user will need to re-authenticate.
            </div>
            <div class="form-group">
              <label>Refresh Token</label>
              <textarea class="input" rows="4" placeholder="Paste the refresh token to revoke"></textarea>
            </div>
            <button class="btn btn-danger btn-small">🗑️ Revoke Token</button>
          </div>
        </div>
      </main>
    </div>
  </div>
</template>
