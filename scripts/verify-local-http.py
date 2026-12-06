"""Check real Kestrel body limits and throttling. Run inside the WSL publish directory.
Starts its own loopback server; no account or database modifications.
"""
import collections
import concurrent.futures
import http.client
import json
import os
import subprocess
import time

env = dict(os.environ, ASPNETCORE_ENVIRONMENT='Development', ASPNETCORE_URLS='http://127.0.0.1:5087',
           Logging__LogLevel__Default='Error',
           ConnectionStrings__TournamentDb='Host=127.0.0.1;Port=1;Database=unused;Username=unused')
with open('http-smoke-api.log', 'w') as log:
    api = subprocess.Popen(['dotnet', 'published-check/TournamentManager.Api.dll'], env=env, stdout=log, stderr=log)
    try:
        def get():
            conn = http.client.HTTPConnection('127.0.0.1', 5087, timeout=10)
            try:
                conn.request('GET', '/api/auth/providers')
                response = conn.getresponse()
                response.read()
                if response.status == 429:
                    assert response.getheader('Retry-After')
                return response.status
            finally:
                conn.close()
        for _ in range(100):
            if api.poll() is not None:
                raise RuntimeError('Kestrel stopped; see http-smoke-api.log')
            try:
                assert get() == 200
                break
            except ConnectionError:
                time.sleep(.1)
        else:
            raise RuntimeError('Kestrel did not start')
        body = json.dumps({'email': 'x' * 1_048_576, 'password': 'local test password'}).encode()
        statuses = []
        for chunked in (False, True):
            conn = http.client.HTTPConnection('127.0.0.1', 5087, timeout=10)
            conn.request('POST', '/api/auth/login', body=iter([body]) if chunked else body,
                         headers={'Content-Type': 'application/json'}, encode_chunked=chunked)
            response = conn.getresponse()
            statuses.append(response.status)
            response.read(); conn.close()
        assert statuses == [413, 413], statuses
        with concurrent.futures.ThreadPoolExecutor(max_workers=5) as pool:
            counts = collections.Counter(pool.map(lambda _: get(), range(150)))
        assert counts[429] > 0 and counts[200] > 0 and not (counts.keys() - {200, 429}), counts
        print(json.dumps({'body_with_length': statuses[0], 'chunked_body': statuses[1],
                          'five_concurrent_clients': dict(counts), 'retry_after_present': True}))
    finally:
        api.terminate()
        try:
            api.wait(timeout=10)
        except subprocess.TimeoutExpired:
            api.kill(); api.wait()
