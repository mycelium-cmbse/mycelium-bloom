# Deploying Bloom on OpenShift

```
browser ──HTTPS──▶ OpenShift router ──TLS passthrough──▶ bloom-nginx :8443 ──HTTP──▶ bloom :8080
                   (Route "bloom")                       (terminates TLS)            (Blazor Server)
```

The OpenShift router does not decrypt anything: it forwards the encrypted stream to nginx, which holds the certificate and proxies plain HTTP, including the `/_blazor` WebSocket, to Bloom. Bloom is reachable only from nginx (NetworkPolicy) and trusts `X-Forwarded-*` headers only from the pod network (`ReverseProxy__KnownNetwork`).

| File | Content |
|---|---|
| `kustomization.yaml` | The values you edit: namespace, image tags, public host name, pod network CIDR |
| `bloom.yaml` | Bloom Deployment and Service |
| `nginx.yaml`, `nginx.conf` | nginx Deployment, Service and configuration |
| `route.yaml` | The public entry point (TLS passthrough, HTTP redirected to HTTPS) |
| `network-policies.yaml` | Router → nginx → Bloom, nothing else |

The certificate Secret `bloom-tls` is created by hand and never committed.

## Prerequisites

- The `oc` CLI, and an account allowed to create resources in an OpenShift project.
- A Bloom release later than 0.1.0, published publicly on `ghcr.io/mycelium-cmbse/mycelium-bloom`; 0.1.0 predates `ReverseProxy__KnownNetwork` and would not trust nginx.
- A host name for Bloom. A name under the cluster's application domain (`<name>.apps.<cluster-domain>`) resolves to the router already; any other name needs a DNS CNAME to the router's canonical host name (`oc get route bloom -o jsonpath='{.status.ingress[0].routerCanonicalHostname}'`).
- A certificate and private key for that host name in PEM format, the certificate file containing the full chain (server certificate first, then intermediates).
- The cluster must be able to pull from `ghcr.io` and `docker.io`. If it only pulls through an internal mirror, change the image names in `kustomization.yaml` (`images[].newName`).

## First deployment

1. **Log in.** In the web console, open your user menu → *Copy login command*, then run the `oc login --token=… --server=…` it shows.

2. **Select the project.** `oc project mycelium-cmbse-bloom`. To deploy into another project, change `namespace:` in `kustomization.yaml`.

3. **Find the pod network.** Run `oc get network.config.openshift.io cluster -o jsonpath='{.status.clusterNetwork[*].cidr}'`. If you are not allowed to, ask the administrators for the *cluster network CIDR*; the OpenShift default is `10.128.0.0/14`.

4. **Edit `kustomization.yaml`.** Set `PUBLIC_HOST` to the host name (no scheme, no port), `POD_NETWORK_CIDR` to the value from step 3, and, to pin a release instead of following `latest`, `newTag` of the Bloom image.

5. **Create the TLS Secret.**
   ```bash
   oc create secret tls bloom-tls --cert=fullchain.pem --key=privkey.pem
   ```

6. **Preview, then validate against the cluster.**
   ```bash
   oc kustomize deploy/openshift
   oc apply -k deploy/openshift --dry-run=server
   ```

7. **Deploy.**
   ```bash
   oc apply -k deploy/openshift
   oc rollout status deployment/bloom
   oc rollout status deployment/bloom-nginx
   ```

8. **Verify.**
   ```bash
   curl -sI https://<PUBLIC_HOST>/ | grep -iE "^HTTP|strict-transport-security"
   curl -sI http://<PUBLIC_HOST>/ | grep -iE "^HTTP|location"
   ```
   The first must return `200` and a `Strict-Transport-Security` header; Bloom only sends that header when it trusts nginx's `X-Forwarded-Proto: https`, so its presence proves the proxy chain is correct. The second must redirect to `https://`. Then open the site in a browser and open a project: the page must stay interactive, which requires the WebSocket to pass.

## Let's Encrypt certificate with certbot

Let's Encrypt validates the host name by fetching `http://<PUBLIC_HOST>/.well-known/acme-challenge/<token>` from the internet; the Route redirects it to HTTPS and nginx answers it from `/tmp/acme` in its own pod. Certificates last 90 days and Let's Encrypt sends no expiry reminders: renew every 60 days by repeating steps 2–4. Check the current expiry with `oc get secret bloom-tls -o jsonpath='{.data.tls\.crt}' | base64 -d | openssl x509 -noout -enddate`.

In Git Bash, run `export MSYS_NO_PATHCONV=1` first so container paths are not rewritten as Windows paths.

1. **Once:** `podman volume create certbot`. The volume keeps the Let's Encrypt account and certificates between renewals.

2. **Request the certificate.** Add `--dry-run` to rehearse against the Let's Encrypt staging service first; failed real attempts count against rate limits. The first run asks for an e-mail address and acceptance of the terms.
   ```bash
   HOST=mycelium-bloom.apps.ocp4.innershift.sodigital.io
   podman run -it --rm -v certbot:/etc/letsencrypt docker.io/certbot/certbot certonly --manual --preferred-challenges http -d "$HOST"
   ```

3. **Publish the challenge.** certbot prints a line of data and a URL ending in a token, then waits: do not press Enter yet. In a second terminal, write the data into nginx and check it is served:
   ```bash
   oc exec deploy/bloom-nginx -- sh -c 'mkdir -p /tmp/acme/.well-known/acme-challenge && printf %s "<data>" > /tmp/acme/.well-known/acme-challenge/<token>'
   curl -sL http://mycelium-bloom.apps.ocp4.innershift.sodigital.io/.well-known/acme-challenge/<token>
   ```
   When `curl` prints the data, press Enter in certbot. The file is lost if the nginx pod restarts in between; write it again. With more than one nginx replica, write it into every pod.

4. **Install it.**
   ```bash
   podman run --rm -v certbot:/le --entrypoint cat docker.io/certbot/certbot /le/live/$HOST/fullchain.pem > fullchain.pem
   podman run --rm -v certbot:/le --entrypoint cat docker.io/certbot/certbot /le/live/$HOST/privkey.pem > privkey.pem
   oc create secret tls bloom-tls --cert=fullchain.pem --key=privkey.pem --dry-run=client -o yaml | oc apply -f -
   oc rollout restart deployment/bloom-nginx
   rm fullchain.pem privkey.pem
   ```
   `curl -sI https://$HOST/` now succeeds without `-k`.

## Day-to-day operations

- **Upgrade Bloom.** With `newTag: latest`, publishing a stable release moves the tag but does not touch the cluster: run `oc rollout restart deployment/bloom` to pull it. With a pinned tag, change `newTag`, then `oc apply -k deploy/openshift`. Connected users see Blazor's reconnect prompt and must reload.
- **Roll back.** `latest` cannot be rolled back, because it already names the new image: pin `newTag` to the previous release and apply. With a pinned tag, `oc rollout undo deployment/bloom`, then restore the previous `newTag` in Git so the next apply does not redo the upgrade.
- **Renew the certificate.** For Let's Encrypt, follow [the certbot steps](#lets-encrypt-certificate-with-certbot). Otherwise replace the Secret and restart nginx, which reads the certificate only at start-up:
  ```bash
  oc create secret tls bloom-tls --cert=fullchain.pem --key=privkey.pem --dry-run=client -o yaml | oc apply -f -
  oc rollout restart deployment/bloom-nginx
  ```
- **Change nginx configuration.** Edit `nginx.conf` and apply; the generated ConfigMap name changes, which rolls nginx automatically.
- **Logs.** `oc logs deployment/bloom` and `oc logs deployment/bloom-nginx` (add `-f` to follow).
- **Status.** `oc get pods,svc,route`; `oc describe pod <name>` shows probe failures and scheduling events.
- **Remove everything.** `oc delete -k deploy/openshift`, then `oc delete secret bloom-tls`.

## Troubleshooting

| Symptom | Cause |
|---|---|
| Bloom pod `ImagePullBackOff` | The tag in `newTag` does not exist on GHCR, or the package is not public |
| nginx pod `ImagePullBackOff` | Docker Hub unreachable or rate-limited: use a mirror (`images[].newName`) |
| nginx `CrashLoopBackOff`, log `cannot load certificate` | `bloom-tls` missing, or the key does not match the certificate |
| nginx log `host not found in upstream "bloom"` | The `bloom` Service is missing from the namespace |
| Browser shows `400 Bad Request` | The host name in the browser differs from `PUBLIC_HOST` (`AllowedHosts`) |
| Bloom pod never ready, probe `400` | Same as above, from the probe's `Host` header |
| No `Strict-Transport-Security` header | `POD_NETWORK_CIDR` does not contain nginx's pod IP (`oc get pod -o wide`) |
| Route `Application is not available` | nginx not ready, or `PUBLIC_HOST` DNS points elsewhere |
| Blazor "Attempting to reconnect" loops | The WebSocket is cut: check the Route's `timeout-tunnel` annotation and nginx logs |

## Limits of this setup

- **One Bloom replica.** Each user's Blazor circuit lives in the memory of one pod, and nginx balances across the Bloom Service without stickiness. Scaling Bloom requires sticky routing from nginx to individual pods and shared Data Protection keys.
- **Client addresses.** A passthrough Route is plain TCP, so nginx and Bloom see the router's address instead of the browser's. Preserving it requires the PROXY protocol on the cluster's ingress controller, a cluster-wide administrator setting.
- **Data Protection keys** are kept in the pod's `/tmp` and are lost when the pod is replaced; users reload once after a redeployment.
