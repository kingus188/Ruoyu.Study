#!/usr/bin/env python3
"""Validate the pinned executable vocabulary and report explicit v1 wire drift.

No runtime data or credentials are read. A baseline can be a saved released
artifact (for example git show BASE:path > baseline.json). Additive changes
require --allow-additive plus updated provider/consumer fixtures; breaking
changes require another version while the old published path stays available.
"""
import argparse
import copy
import json
import subprocess
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
# Vendored consumer snapshot of the Emenda-owned published contract (ADR-0031);
# the mistake service tree no longer exists in this repository.
ARTIFACT = ROOT / 'src/ruoyu.common/backend/Ruoyu.Study.MistakeBff.HttpClients/Contracts/mistake-http-v3.json'
V5_ARTIFACT = ARTIFACT.with_name('mistake-http-v5.json')
V4_ARTIFACT = ARTIFACT.with_name('mistake-http-v4.json')
V5_BOUNDS = {'minimum', 'maximum', 'minLength', 'maxLength', 'minItems', 'maxItems'}
METHODS = {'get', 'post', 'put', 'delete', 'patch', 'head', 'options', 'trace'}
VOCABULARY = {'type', 'properties', 'required', 'additionalProperties', '$ref', 'anyOf', 'items', 'enum', 'const', 'format', 'pattern', 'description'}

def check(document):
    errors = []
    version = document.get('info', {}).get('version')
    vocabulary = VOCABULARY | V5_BOUNDS | {'default'} if version == 'mistake-http-v5' else VOCABULARY
    if document.get('openapi') != '3.1.0' or document.get('info', {}).get('version') not in {'mistake-http-v1', 'mistake-http-v2', 'mistake-http-v3', 'mistake-http-v5'}:
        errors.append('The artifact must identify OpenAPI3.1 and a supported Mistake contract version.')
    def schema(value, location):
        for key in value:
            if key not in vocabulary and not key.startswith('x-ruoyu'):
                errors.append(f'{location}: unsupported executable schema keyword {key}')
        if '$ref' in value:
            try:
                target = document
                for part in value['$ref'][2:].split('/'):
                    target = target[part.replace('~1', '/').replace('~0', '~')]
            except (KeyError, TypeError):
                errors.append(f'{location}: unresolved reference')
        for name, child in value.get('properties', {}).items():
            schema(child, location + '.' + name)
        if any(field not in value.get('properties', {}) for field in value.get('required', [])):
            errors.append(f'{location}: required field is not declared')
        for index, child in enumerate(value.get('anyOf', [])):
            schema(child, location + f'.anyOf[{index}]')
        if 'items' in value:
            schema(value['items'], location + '.items')
    for name, value in document.get('components', {}).get('schemas', {}).items():
        schema(value, name)
    operations = 0
    for path, entry in document.get('paths', {}).items():
        if not path.startswith('/api/mistakes'):
            errors.append('A business spec may not silently absorb another namespace.')
        for method, operation in entry.items():
            if method not in METHODS:
                continue
            operations += 1
            if operation.get('x-ruoyu', {}).get('enabledBy') == 'ConversationCollection.Enabled' and operation.get('security') != [{'EmendaApiKey': [], 'QuestionCollectionKey': []}]:
                errors.append(f'{method} {path}: conversation operations require both product and collection credentials')
            if path.startswith('/api/mistakes/intakes/') or path.startswith('/api/mistakes/returns/'):
                authorization = operation.get('x-ruoyu', {}).get('authorization', {})
                if operation.get('security') != [{'Bearer': []}] or authorization.get('compatibility') != 'always authenticated Admin subject; no anonymous compatibility window':
                    errors.append(f'{method} {path}: intake routes always require an authenticated Admin subject')
            if not operation.get('x-ruoyu', {}).get('authorization') or not operation['x-ruoyu'].get('semantics'):
                errors.append(f'{method} {path}: missing conditional authorization/business outcomes')
            if not {'200', '400', '401', '403', '404', '405', '409', '503', 'default'} <= operation.get('responses', {}).keys():
                errors.append(f'{method} {path}: incomplete application/framework error surface')
            for parameter in operation.get('parameters', []):
                schema(parameter['schema'], path + '.' + parameter['name'])
            for response in operation.get('responses', {}).values():
                for content in response.get('content', {}).values():
                    schema(content['schema'], path + '.response')
            for content in operation.get('requestBody', {}).get('content', {}).values():
                schema(content['schema'], path + '.request')
    if operations != document.get('x-ruoyu', {}).get('businessOperationCount', 0) + document.get('x-ruoyu', {}).get('optionalBusinessOperationCount', 0):
        errors.append('Operation inventory metadata differs from artifact (runtime equality is tested independently).')
    return errors

def differences(old, new):
    """Conservative review gate. True means incompatible; False means additive."""
    results = []
    def change(location, breaking, reason):
        results.append({'location': location, 'breaking': breaking, 'reason': reason})
    old_paths, new_paths = old['paths'], new['paths']
    for path in sorted(set(old_paths) | set(new_paths)):
        for method in sorted(METHODS):
            before, after = old_paths.get(path, {}).get(method), new_paths.get(path, {}).get(method)
            location = method + ' ' + path
            if before is None and after is not None:
                change(location, False, 'added route: inventory and actual fixtures must be updated')
            elif before is not None and after is None:
                change(location, True, 'removed route')
            elif before is not None:
                for field in ('parameters', 'requestBody', 'security'):
                    if before.get(field) != after.get(field):
                        change(location, True, field + ' changed: explicit compatibility classification required')
                if before['x-ruoyu']['authorization'] != after['x-ruoyu']['authorization']:
                    change(location, True, 'conditional authorization changed')
                old_semantics, new_semantics = before['x-ruoyu']['semantics'], after['x-ruoyu']['semantics']
                if old_semantics != new_semantics:
                    # New optional request inputs may document their own conditional semantics.
                    # Existing input outcomes, schema and authorization remain independently pinned.
                    old_ref = before.get('requestBody', {}).get('content', {}).get('application/json', {}).get('schema', {}).get('$ref')
                    new_ref = after.get('requestBody', {}).get('content', {}).get('application/json', {}).get('schema', {}).get('$ref')
                    old_request = old['components']['schemas'].get((old_ref or '').rsplit('/', 1)[-1], {})
                    new_request = new['components']['schemas'].get((new_ref or '').rsplit('/', 1)[-1], {})
                    added = new_semantics.keys() - old_semantics.keys()
                    optional_inputs = new_request.get('properties', {}).keys() - old_request.get('properties', {}).keys()
                    optional_inputs -= set(new_request.get('required', []))
                    compatible_extension = (old_ref == new_ref and bool(old_ref) and bool(added)
                        and added <= optional_inputs
                        and all(new_semantics.get(key) == value for key, value in old_semantics.items()))
                    change(location, not compatible_extension,
                        'added optional input semantics' if compatible_extension else 'business outcome semantics changed')
                for status in before['responses']:
                    if status not in after['responses']:
                        change(location, True, 'removed response ' + status)
                    elif before['responses'][status].get('content') != after['responses'][status].get('content'):
                        change(location, True, 'response schema/content changed ' + status)
                    elif before['responses'][status].get('x-ruoyu-empty-or-non-json') != after['responses'][status].get('x-ruoyu-empty-or-non-json'):
                        change(location, True, 'framework error content alternatives changed ' + status)
                for status in after['responses'].keys() - before['responses'].keys():
                    change(location, False, 'added response ' + status)
    def schemas(before, after, location, request):
        if {k:v for k,v in before.items() if k.startswith('x-ruoyu')} != {k:v for k,v in after.items() if k.startswith('x-ruoyu')}:
            change(location, True, 'binding defaults or business value semantics changed')
        for field in ('type', '$ref', 'enum', 'const', 'format', 'pattern', 'anyOf', 'additionalProperties', 'minimum', 'maximum', 'minLength', 'maxLength', 'minItems', 'maxItems'):
            if before.get(field) != after.get(field):
                change(location, True, field + ' changed')
        old_required, new_required = set(before.get('required', [])), set(after.get('required', []))
        if old_required - new_required:
            change(location, True, 'removed required fields')
        if new_required - old_required:
            change(location, request, 'added required fields')
        bp, ap = before.get('properties', {}), after.get('properties', {})
        for field in bp.keys() - ap.keys():
            change(location + '.' + field, True, 'removed field')
        for field in ap.keys() - bp.keys():
            change(location + '.' + field, request and field in new_required, 'added field')
        for field in bp.keys() & ap.keys():
            schemas(bp[field], ap[field], location + '.' + field, request)
        if 'items' in before and 'items' in after:
            schemas(before['items'], after['items'], location + '[]', request)
        elif ('items' in before) != ('items' in after):
            change(location, True, 'array item contract changed')
    bs, ns = old['components']['schemas'], new['components']['schemas']
    for name in bs.keys() - ns.keys():
        change(name, True, 'removed schema')
    for name in bs.keys() & ns.keys():
        schemas(bs[name], ns[name], name, name.endswith('Request'))
    return sorted(results, key=lambda entry: (entry['location'], entry['reason']))

def conversation_v5_transition_rejected(baseline, current):
    """Restore every reviewed additive v5 member, then compare the entire v4 document."""
    paths = {'/api/mistakes/conversation-collections': 'post', '/api/mistakes/conversation-collections/{id}': 'get',
        '/api/mistakes/conversation-collections/stop': 'post', '/api/mistakes/{id}/conversation-analysis': 'post'}
    names = {'ConversationQuestionAnalysis', 'ConversationQuestionSnapshot', 'ConversationQuestionSource', 'ConversationStudentAttempt', 'ConversationQuestionImage'}
    if baseline.get('info', {}).get('version') != 'mistake-http-v4' or current.get('info', {}).get('version') != 'mistake-http-v5':
        return True
    if set(current['paths']) - set(baseline['paths']) != set(paths) or set(current['components']['schemas']) - set(baseline['components']['schemas']) != names:
        return True
    restored = copy.deepcopy(current)
    for path, method in paths.items():
        operation = restored['paths'].pop(path)
        if set(operation) != {method} or operation[method].get('x-ruoyu', {}).get('enabledBy') != 'ConversationCollection.Enabled':
            return True
        if operation[method].get('security') != [{'EmendaApiKey': [], 'QuestionCollectionKey': []}]:
            return True
    for name in names:
        restored['components']['schemas'].pop(name)
    properties = restored['components']['schemas']['MistakeItemDto']['properties']
    if properties.pop('conversationSource', None) != {'$ref': '#/components/schemas/ConversationQuestionSnapshot'} or properties.pop('conversationActive', None) != {'type': 'boolean'}:
        return True
    for parameter in restored['paths']['/api/mistakes']['get']['parameters']:
        if parameter['name'] == 'reviewStatus':
            if parameter.pop('description', None) != '0: all; 1-3: stored review status; 4: learner-visible confirmed uploads and complete active automatic conversation items. 4 is never a stored review status.':
                return True
    review = restored['paths']['/api/mistakes/{id}/review']['post']
    if review.pop('description', None) != 'Conversation items require a trusted product caller or authorized teacher reviewer. Rejection is local, preserves snapshots/images and does not invoke upload return workflows; optional returnReason is a local review explanation (maximum 2000 characters). Omitted rootCause preserves the conversation teacher analysis. Existing upload and extraction review rules remain unchanged.':
        return True
    schemes = restored['components']['securitySchemes']
    for name, header in [('EmendaApiKey', 'X-Emenda-Api-Key'), ('QuestionCollectionKey', 'X-Question-Collection-Key')]:
        if schemes.pop(name, None) != {'type': 'apiKey', 'in': 'header', 'name': header}:
            return True
    restored['info']['version'] = baseline['info']['version']
    metadata = restored['x-ruoyu']
    transition = metadata.get('versionChange', {})
    if transition.get('previousVersion') != 'mistake-http-v4' or transition.get('previousArtifact') != 'mistake-http-v4.json' or not transition.get('reason'):
        return True
    approved = {method + ' ' + path for path, method in paths.items()} | {
        'get /api/mistakes parameters.reviewStatus', 'post /api/mistakes/{id}/review', 'components.schemas.MistakeItemDto',
        *('components.schemas.' + name for name in names)}
    if set(transition.get('changedLocations', [])) != approved:
        return True
    metadata['versionChange'] = baseline['x-ruoyu']['versionChange']
    if metadata.get('consumerMethods') != baseline['x-ruoyu']['consumerMethods'] + 4:
        return True
    metadata['consumerMethods'] = baseline['x-ruoyu']['consumerMethods']
    retired = '/api/integrations/storage-audit/references'
    if retired in metadata.get('otherNamespaces', {}):
        return True
    if retired in baseline['x-ruoyu']['otherNamespaces']:
        metadata['otherNamespaces'][retired] = baseline['x-ruoyu']['otherNamespaces'][retired]
    if metadata.get('businessOperationCount', 0) + metadata.get('optionalBusinessOperationCount', 0) != baseline['x-ruoyu']['businessOperationCount'] + 4:
        return True
    metadata['businessOperationCount'] = baseline['x-ruoyu']['businessOperationCount']
    metadata.pop('optionalBusinessOperationCount', None)
    published = metadata['ops'].pop('GET /contracts/mistake-http-v5.json', None)
    previous = baseline['x-ruoyu']['ops']['GET /contracts/mistake-http-v4.json']
    if published != previous:
        return True
    # Retaining the old publication route is allowed; changing its bytes is not.
    metadata['ops'].setdefault('GET /contracts/mistake-http-v4.json', previous)
    return restored != baseline

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--check-v5', action='store_true', help='Check conversation v5 against the exact preserved product v4, leaving the default v3 gate unchanged.')
    parser.add_argument('--artifact', type=Path, default=ARTIFACT)
    parser.add_argument('--baseline', type=Path)
    parser.add_argument('--baseline-ref', help='Compare the released artifact at a local Git ref; absence of the artifact identifies an initial v1 release.')
    parser.add_argument('--allow-additive', action='store_true')
    args = parser.parse_args()
    if args.check_v5:
        artifact = V5_ARTIFACT if args.artifact == ARTIFACT else args.artifact
        current = json.loads(artifact.read_text())
        baseline = json.loads((args.baseline or V4_ARTIFACT).read_text())
        errors = check(current)
        rejected = conversation_v5_transition_rejected(baseline, current)
        print(json.dumps({'errors': errors, 'result': 'FAIL' if errors or rejected else 'PASS', 'transitionRejected': rejected}, indent=2))
        return 1 if errors or rejected else 0
    current = json.loads(args.artifact.read_text())
    errors = check(current)
    baseline = json.loads(args.baseline.read_text()) if args.baseline else None
    initial_version = False
    if args.baseline_ref:
        subprocess.run(['git', 'rev-parse', '--verify', args.baseline_ref], cwd=ROOT, check=True, capture_output=True)
        path = args.artifact.relative_to(ROOT).as_posix()
        tree = subprocess.run(['git', 'ls-tree', args.baseline_ref, '--', path], cwd=ROOT, check=True, capture_output=True, text=True)
        if not tree.stdout.strip():
            previous = current.get('x-ruoyu', {}).get('versionChange', {}).get('previousArtifact')
            if previous and Path(previous).name == previous:
                path = args.artifact.with_name(previous).relative_to(ROOT).as_posix()
                tree = subprocess.run(['git', 'ls-tree', args.baseline_ref, '--', path], cwd=ROOT, check=True, capture_output=True, text=True)
            if not tree.stdout.strip():
                initial_version = True
        if tree.stdout.strip():
            source = subprocess.run(['git', 'show', args.baseline_ref + ':' + path], cwd=ROOT, check=True, capture_output=True, text=True)
            baseline = json.loads(source.stdout)
            if baseline.get('info', {}).get('version') != current.get('info', {}).get('version'):
                archived = ROOT / path
                if not archived.exists() or archived.read_text() != source.stdout:
                    errors.append('A new version must preserve the previous published artifact byte for byte.')
    drift = differences(baseline, current) if baseline else []
    transition = current.get('x-ruoyu', {}).get('versionChange', {})
    new_version = baseline is not None and baseline.get('info', {}).get('version') != current.get('info', {}).get('version')
    if new_version:
        pair = (baseline.get('info', {}).get('version'), current.get('info', {}).get('version'))
        if pair == ('mistake-http-v1', 'mistake-http-v2'):
            approved = {'post /api/mistakes/{id}/review', 'SourceReturnView.state', 'ReviewMistakeItemResponse.returnState'}
            previous_artifact = 'mistake-http-v1.json'
            rejected = any(item['breaking'] and item['location'] not in approved for item in drift)
        elif pair == ('mistake-http-v2', 'mistake-http-v3'):
            approved = {'post /api/mistakes/{id}/review.x-ruoyu.semantics.completion',
                'post /api/mistakes/{id}/review.x-ruoyu.semantics.disabled'}
            previous_artifact = 'mistake-http-v2.json'
            # Locations are documentation, never a broad exception for a whole operation.
            # Reconstruct the only registered document and compare every other member,
            # including schema annotations, security schemes and publication metadata.
            expected = copy.deepcopy(baseline)
            expected['info']['version'] = 'mistake-http-v3'
            semantics = expected['paths']['/api/mistakes/{id}/review']['post']['x-ruoyu']['semantics']
            semantics['completion'] = 'managed and enabled legacy accepted Rejected202 innerfalse return_pending while Capturing/Prepared/Sending; only durableCompleted200 innertrue; exact existingCompleted authenticated replay200, canonical conflict409'
            semantics['disabled'] = 'SourceReturns or LegacyReturns off503 before new effects; legacy new/pending503 without intent/lease/OSS/Student writes; completed exact history replay remains authenticated; enabling legacy requires Student, strict/resource, RS256 service credentials and normal HTTPS before DB/OSS'
            ops = expected['x-ruoyu']['ops']
            ops['GET /contracts/mistake-http-v3.json'] = ops.pop('GET /contracts/mistake-http-v2.json')
            expected['x-ruoyu']['versionChange'] = transition
            rejected = expected != current
            if rejected:
                # Later reviewed additive evolution of the current artifact (new
                # routes/schemas) must remain additive everywhere and leave the
                # historical transition shell — everything outside paths, schemas,
                # the derived operation count and the transition metadata — intact.
                def shell(document):
                    remainder = copy.deepcopy(document)
                    remainder.pop('paths', None)
                    remainder.get('components', {}).pop('schemas', None)
                    x_ruoyu = remainder.get('x-ruoyu', {})
                    x_ruoyu.pop('businessOperationCount', None)
                    x_ruoyu.pop('versionChange', None)
                    return remainder
                rejected = (not args.allow_additive
                    or any(item['breaking'] for item in differences(expected, current))
                    or shell(expected) != shell(current))
            if rejected:
                errors.append('The v2 to v3 transition only changes the two exact reviewed availability semantics and publication version.')
        else:
            approved = set()
            previous_artifact = None
            rejected = True
            errors.append('Only the reviewed v1 to v2 and v2 to v3 transitions are registered.')
        if transition.get('previousVersion') != baseline.get('info', {}).get('version'):
            errors.append('A version transition must name its actual previous published version.')
        accepted_locations = set(transition.get('changedLocations', []))
        if accepted_locations != approved or transition.get('previousArtifact') != previous_artifact or not transition.get('reason'):
            errors.append('The version transition must retain its reviewed locations, previous artifact and decision reason.')
    else:
        rejected = any(item['breaking'] or not args.allow_additive for item in drift)
    print(json.dumps({'errors': errors, 'drift': drift, 'initial_version': initial_version, 'result': 'FAIL' if errors or rejected else 'PASS'}, indent=2))
    return 1 if errors or rejected else 0

if __name__ == '__main__':
    raise SystemExit(main())
