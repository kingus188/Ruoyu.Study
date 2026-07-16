$ErrorActionPreference = 'Continue'
$JENKINS = 'http://192.168.55.10:8080'
$AUTH = 'admin:Qwe123'
$COOKIE = "$env:TEMP\jenkins-cookie2.txt"

Write-Host "=== Get CSRF crumb ===" -ForegroundColor Cyan
$crumbResp = & curl.exe -s -c $COOKIE -u $AUTH -H 'Accept: application/json' "$JENKINS/crumbIssuer/api/json"
$crumbJson = $crumbResp | ConvertFrom-Json
$crumbField = $crumbJson.crumbRequestField
$crumbValue = $crumbJson.crumb
Write-Host "Crumb: $crumbValue"

# Groovy script to inspect filesystem and job config
$groovy = @'
import java.io.File

// 1. Check /srv/repo
def repo = new File("/srv/repo")
println "=== /srv/repo exists: " + repo.exists()
if (repo.exists()) {
    println "/srv/repo is directory: " + repo.isDirectory()
    println "/srv/repo list (top 10):"
    repo.list()?.take(10)?.each { println "  " + it }
}

// 2. Check Jenkinsfile path
def jf = new File("/srv/repo/src/services/QuantumZhou.Identity/Jenkinsfile")
println ""
println "=== Jenkinsfile path ==="
println "Path: " + jf.getAbsolutePath()
println "Exists: " + jf.exists()
if (jf.exists()) {
    println "Length: " + jf.length() + " bytes"
    println "Readable: " + jf.canRead()
    println "--- First 20 lines ---"
    jf.readLines().take(20).each { println it }
}

// 3. Check intermediate dirs
println ""
println "=== Path walk ==="
def parts = ["/srv", "/srv/repo", "/srv/repo/src", "/srv/repo/src/services", "/srv/repo/src/services/QuantumZhou.Identity"]
parts.each { p ->
    def f = new File(p)
    println p + " -> exists=" + f.exists() + (f.exists() ? " (isDir=" + f.isDirectory() + ")" : "")
}

// 4. Who am I (jenkins process user)
println ""
println "=== Process user ==="
println "user.name: " + System.getProperty("user.name")
println "user.home: " + System.getProperty("user.home")
'@

Write-Host ""
Write-Host "=== Run Script Console ===" -ForegroundColor Cyan
# URL-encode the script
$encoded = [System.Uri]::EscapeDataString($groovy)
$body = "script=$encoded"

$result = & curl.exe -s -b $COOKIE -u $AUTH -H "$crumbField`: $crumbValue" -H 'Content-Type: application/x-www-form-urlencoded' -X POST --data-raw $body "$JENKINS/scriptText"
Write-Host $result
