<template>
  <div class="auth-page">
    <div class="auth-card">
      <div class="auth-card-header">
        <span>🔐 Admin Sign In</span>
      </div>
      <div class="auth-card-body">
        <div class="form-group">
          <label>Username</label>
          <div class="input-wrap">
            <span class="icon">👤</span>
            <input type="text" placeholder="Enter admin username" value="admin">
          </div>
        </div>

        <div class="form-group">
          <label>Password</label>
          <div class="input-wrap">
            <span class="icon">🔒</span>
            <input type="password" placeholder="Enter password" value="••••••••">
          </div>
        </div>

        <label class="checkbox-wrap">
          <input type="checkbox" checked>
          <span>Remember me for 7 days</span>
        </label>

        <button class="btn btn-primary">🔐 Sign In</button>
      </div>
    </div>
  </div>
</template>
