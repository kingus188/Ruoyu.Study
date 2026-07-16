// Ruoyu.Study - Phase 1 Jenkins Pipeline
//
// Single orchestrator pipeline that reuses the existing build + test scripts:
//   - script/build-script/00-all.build.sh   (build all 15 docker images)
//   - docs/deploy-test/scripts/run-all-tests.sh  (T1-T10 integration tests)
//
// Why this shape first:
//   - Lowest friction: reuse scripts that are already maintained and tested
//   - The Jenkins controller runs inside Docker; it uses the host Docker socket
//     (bind-mounted at /var/run/docker.sock) to build images and run containers.
//   - The repo is mounted read-only at /mnt/data1/Ruoyu.Study by start.sh, so we read
//     Jenkinsfile / build scripts / source from there and never need to clone.
//
// Migration path to per-service pipelines (Phase 2):
//   - Extract this Jenkinsfile's shared logic into ci/jenkins-shared/vars/
//   - Give each service its own Jenkinsfile under its own directory
//   - Use path-based triggering to skip unrelated services

pipeline {
    agent any

    options {
        timestamps()
        timeout(time: 60, unit: 'MINUTES')
        buildDiscarder(logRotator(numToKeepStr: '20'))
        disableConcurrentBuilds()
    }

    environment {
        // The repo is mounted read-only at /mnt/data1/Ruoyu.Study by the Jenkins container.
        REPO_DIR = '/mnt/data1/Ruoyu.Study'
        // Where to write test report artifacts (must be writable by jenkins user).
        REPORT_DIR = "${env.WORKSPACE}/reports"
    }

    stages {
        stage('Preflight') {
            steps {
                sh '''
                    set -e
                    echo "=== Jenkins user ==="
                    id
                    echo ""
                    echo "=== Docker access from inside Jenkins ==="
                    docker info --format 'Server Version: {{.ServerVersion}}' || {
                        echo "FATAL: cannot reach host Docker daemon. Check /var/run/docker.sock bind-mount and --group-add."
                        exit 1
                    }
                    echo ""
                    echo "=== Repo mount ==="
                    ls -la "$REPO_DIR" | head -20
                    echo ""
                    echo "=== Build script presence ==="
                    ls -la "$REPO_DIR/script/build-script/00-all.build.sh"
                    ls -la "$REPO_DIR/docs/deploy-test/scripts/run-all-tests.sh"
                '''
            }
        }

        stage('Build All Images') {
            steps {
                sh '''
                    set -e
                    cd "$REPO_DIR"
                    bash script/build-script/00-all.build.sh
                '''
            }
        }

        stage('Integration Test') {
            steps {
                sh '''
                    set +e  # tests should run to completion even on failure
                    mkdir -p "$REPORT_DIR"
                    cd "$REPO_DIR"
                    bash docs/deploy-test/scripts/run-all-tests.sh --no-report > "$REPORT_DIR/test-output.log" 2>&1
                    TEST_EXIT=$?
                    cp "$REPORT_DIR/test-output.log" "$REPORT_DIR/test-output-${BUILD_NUMBER}.log"
                    echo "Test exit code: $TEST_EXIT"
                    # Print the summary lines so they show up in Jenkins console
                    tail -60 "$REPORT_DIR/test-output.log"
                    exit $TEST_EXIT
                '''
            }
        }
    }

    post {
        always {
            echo "=== Collecting artifacts ==="
            // The deployment report (if the script wrote it) and the raw test log.
            script {
                sh '''
                    mkdir -p "$REPORT_DIR"
                    cp /mnt/data1/deployment-report.md "$REPORT_DIR/" 2>/dev/null || echo "(no deployment-report.md found)"
                    ls -la "$REPORT_DIR/"
                '''
            }
            archiveArtifacts artifacts: 'reports/**', allowEmptyArchive: true
            junit testResults: 'reports/*.xml', allowEmptyResults: true
        }
        success {
            echo 'Ruoyu.Study build + integration test PASSED'
        }
        unstable {
            echo 'Ruoyu.Study build + integration test UNSTABLE'
        }
        failure {
            echo 'Ruoyu.Study build + integration test FAILED'
        }
    }
}
