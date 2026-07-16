$jobs = @(
    @{name='student-pipeline'; file='src\services\ruoyu.student\Jenkinsfile'}
    @{name='doclibrary-pipeline'; file='src\services\ruoyu.doclibrary\Jenkinsfile'}
    @{name='mistake-pipeline'; file='src\services\ruoyu.mistake\Jenkinsfile'}
    @{name='homework-pipeline'; file='src\services\ruoyu.homework\Jenkinsfile'}
    @{name='vocabulary-pipeline'; file='src\services\ruoyu.vocabulary\Jenkinsfile'}
    @{name='questionbank-pipeline'; file='src\services\ruoyu.questionBank\Jenkinsfile'}
    @{name='identity-pipeline'; file='src\services\QuantumZhou.Identity\Jenkinsfile'}
    @{name='doc-converter-pipeline'; file='src\foundation\doc-converter\Jenkinsfile'}
    @{name='admin-portal-pipeline'; file='src\admin_portal\Jenkinsfile'}
    @{name='teacher-portal-api-pipeline'; file='src\teacher_portal\Jenkinsfile-api'}
    @{name='teacher-portal-web-pipeline'; file='src\teacher_portal\Jenkinsfile-web'}
    @{name='user-portal-api-pipeline'; file='src\user_portal\Jenkinsfile-api'}
    @{name='user-portal-web-pipeline'; file='src\user_portal\Jenkinsfile-web'}
    @{name='assistant-portal-api-pipeline'; file='src\assistant_portal\Jenkinsfile-api'}
    @{name='assistant-portal-web-pipeline'; file='src\assistant_portal\Jenkinsfile-web'}
)

$repoRoot = 'd:\Code\Ruoyu.Study'
$entries = New-Object System.Text.StringBuilder
foreach ($j in $jobs) {
    $fullPath = Join-Path $repoRoot $j.file
    if (-not (Test-Path $fullPath)) {
        Write-Host "SKIP (not found): $($j.name) -> $fullPath"
        continue
    }
    $content = [System.IO.File]::ReadAllText($fullPath)
    $bytes = [System.Text.Encoding]::UTF8.GetBytes($content)
    $b64 = [Convert]::ToBase64String($bytes)
    [void]$entries.AppendLine("    ['$($j.name)', '$b64'],")
}
$entriesStr = $entries.ToString().TrimEnd()

$groovy = @"
import jenkins.model.Jenkins
import org.jenkinsci.plugins.workflow.cps.CpsFlowDefinition
import java.util.Base64

def jenkinsInstance = Jenkins.getInstanceOrNull()
if (jenkinsInstance == null) { println 'Jenkins instance is null'; return }

def updates = [
$entriesStr
]

updates.each { entry ->
    def jobName = entry[0]
    def b64 = entry[1]
    def job = jenkinsInstance.getItem(jobName)
    if (job == null) { println 'NOT FOUND: ' + jobName; return }
    def script = new String(Base64.getDecoder().decode(b64), 'UTF-8')
    job.setDefinition(new CpsFlowDefinition(script, true))
    jenkinsInstance.save()
    println 'RELOADED: ' + jobName + ' (' + script.length() + ' chars)'
}
println 'DONE: all jobs reloaded'
"@

$tempFile = Join-Path $env:TEMP 'reload_jenkins_jobs.groovy'
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllText($tempFile, $groovy, $utf8NoBom)

Write-Host "Groovy script written to: $tempFile"
Write-Host "Posting to Jenkins Script Console..."

$result = curl.exe -s -g --basic -u "admin:qwe123" --data-urlencode "script@$tempFile" "http://192.168.55.10:8080/scriptText"
Write-Output "=== Jenkins Response ==="
Write-Output $result
