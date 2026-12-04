# MCP Apps host library

Official project: <https://github.com/modelcontextprotocol/ext-apps>

`app-bridge.min.js` is the host side of MCP Apps: Bloom shows the apps of the Fabric MCP server with it. It holds the
`app-bridge` export of `@modelcontextprotocol/ext-apps` **2.0.4** and the packages it needs, in one file, because Bloom has no
JavaScript bundler.

| File | SHA-256 |
| --- | --- |
| `app-bridge.min.js` | `5a071b913976b0b3cd3c11fdea69abd15af1868c9ee1ed77dedab75ca5e27f49` |

The file is made with these commands, in an empty folder:

```
npm install --ignore-scripts @modelcontextprotocol/ext-apps@2.0.4 @modelcontextprotocol/client@2.4.0 @modelcontextprotocol/core@2.4.0 zod@4.6.7 esbuild@0.28.2
echo 'export { AppBridge, PostMessageTransport } from "@modelcontextprotocol/ext-apps/app-bridge";' > entry.js
npx esbuild entry.js --bundle --format=esm --platform=browser --target=es2022 --minify --legal-comments=eof --outfile=app-bridge.min.js
```

The licenses of the bundled code are in `wwwroot/licenses/ext-apps.txt`. To update the library, change the versions, run the
commands again, then update the checksum and the licenses.
