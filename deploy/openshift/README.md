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
| `imagestream.yaml` | The Bloom release the cluster follows, re-checked on GHCR every 15 minutes |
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

4. **Edit `kustomization.yaml`.** Set `PUBLIC_HOST` to the host name (no scheme, no port), and `POD_NETWORK_CIDR` to the value from step 3.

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

Let's Encrypt validates the host name by fetching `http://<PUBLIC_HOST>/.well-known/acme-challenge/<token>` from the internet; the Route redirects it to HTTPS and nginx answers it from `/tmp/acme` in its own pod. Certificates last 90 days and Let's Encrypt sends no expiry reminders: renew every 60 days by repeating steps 2–4.

Each step is given for bash (Linux, macOS) and Windows PowerShell; run them from a folder outside the repository. `docker` works in place of `podman`. In Git Bash, use the bash commands after `export MSYS_NO_PATHCONV=1`, and prefix the interactive certbot command with `winpty`.

1. **Once:** `podman volume create certbot`. The volume keeps the Let's Encrypt account and certificates between renewals.

2. **Request the certificate.** Add `--dry-run` to rehearse against the Let's Encrypt staging service first; failed real attempts count against rate limits. The first run asks for an e-mail address and acceptance of the terms.
   ```bash
   HOST_NAME=mycelium-bloom.apps.ocp4.innershift.sodigital.io
   podman run -it --rm -v certbot:/etc/letsencrypt docker.io/certbot/certbot certonly --manual --preferred-challenges http -d "$HOST_NAME"
   ```
   ```powershell
   $HostName = 'mycelium-bloom.apps.ocp4.innershift.sodigital.io'
   podman run -it --rm -v certbot:/etc/letsencrypt docker.io/certbot/certbot certonly --manual --preferred-challenges http -d $HostName
   ```

3. **Publish the challenge.** certbot prints a line of data and a URL ending in a token, then waits: do not press Enter yet. In a second terminal, write the data into nginx and check it is served:
   ```bash
   HOST_NAME=mycelium-bloom.apps.ocp4.innershift.sodigital.io
   TOKEN='<token, the last part of the URL>'
   DATA='<data>'
   oc exec deploy/bloom-nginx -- sh -c "mkdir -p /tmp/acme/.well-known/acme-challenge && printf %s $DATA > /tmp/acme/.well-known/acme-challenge/$TOKEN"
   curl -skL "http://$HOST_NAME/.well-known/acme-challenge/$TOKEN"
   ```
   ```powershell
   $HostName = 'mycelium-bloom.apps.ocp4.innershift.sodigital.io'
   $Token = '<token, the last part of the URL>'
   $Data = '<data>'
   oc exec deploy/bloom-nginx -- sh -c "mkdir -p /tmp/acme/.well-known/acme-challenge && printf %s $Data > /tmp/acme/.well-known/acme-challenge/$Token"
   curl.exe -skL "http://$HostName/.well-known/acme-challenge/$Token"
   ```
   When `curl` prints the data, press Enter in certbot. The file is lost if the nginx pod restarts in between; write it again. With more than one nginx replica, write it into every pod.

4. **Install it.** certbot stores the files as links inside the volume; read them through a container, which follows the links. PowerShell copies them through a mounted folder because its `>` would re-encode them.
   ```bash
   podman run --rm -v certbot:/le --entrypoint cat docker.io/certbot/certbot /le/live/$HOST_NAME/fullchain.pem > fullchain.pem
   podman run --rm -v certbot:/le --entrypoint cat docker.io/certbot/certbot /le/live/$HOST_NAME/privkey.pem > privkey.pem
   oc create secret tls bloom-tls --cert=fullchain.pem --key=privkey.pem --dry-run=client -o yaml | oc apply -f -
   oc rollout restart deployment/bloom-nginx
   rm fullchain.pem privkey.pem
   ```
   ```powershell
   podman run --rm -v certbot:/le -v "${PWD}:/out" --entrypoint sh docker.io/certbot/certbot -c "cp -L /le/live/$HostName/fullchain.pem /le/live/$HostName/privkey.pem /out/"
   oc create secret tls bloom-tls --cert=fullchain.pem --key=privkey.pem --dry-run=client -o yaml | oc apply -f -
   oc rollout restart deployment/bloom-nginx
   Remove-Item fullchain.pem, privkey.pem
   ```
   The site now passes `curl -sI https://<PUBLIC_HOST>/` without `-k`. `podman run --rm -v certbot:/etc/letsencrypt docker.io/certbot/certbot certificates` shows the expiry date.

## Day-to-day operations

- **Upgrade Bloom.** Automatic: the ImageStream re-checks `ghcr.io/mycelium-cmbse/mycelium-bloom:latest` every 15 minutes (the cluster's import interval), and the Deployment's trigger rolls out each new image it finds. Only stable releases move `latest`. To upgrade at once, run `oc import-image bloom:latest`. `oc get istag bloom:latest` shows the image currently followed. Connected users see Blazor's reconnect prompt and must reload.
- **Pin or roll back.** Set `from.name` in `imagestream.yaml` to a release tag, for example `ghcr.io/mycelium-cmbse/mycelium-bloom:0.1.1`, then `oc apply -k deploy/openshift`; the trigger rolls Bloom to it and automatic upgrades stop until `from.name` is back on `latest`. `oc rollout undo` does not work here, because the trigger restores the ImageStream's image.
- **Apply restarts Bloom.** The trigger replaces the Deployment's `:latest` image with the exact image digest; every `oc apply -k` puts `:latest` back, so Bloom restarts, and the trigger may restart it once more.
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
| Bloom pod `ImagePullBackOff`, or `oc describe is bloom` shows an import error | The tag in `imagestream.yaml` does not exist on GHCR, or the package is not public |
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
