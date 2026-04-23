<template>
  <div class="app-container">
    <FloatingParticles />
    <BrandHeader />
    <UploadZone @upload-success="handleUploadSuccess" />
    <LoginDialog />
  </div>
</template>

<script setup>
import FloatingParticles from './components/FloatingParticles.vue'
import BrandHeader from './components/BrandHeader.vue'
import UploadZone from './components/UploadZone.vue'
import LoginDialog from './components/LoginDialog.vue'

const handleUploadSuccess = (file) => {
  console.log('Upload success:', file)
}
</script>

<style>
@import './styles/global.css';
</style>
