const { execFileSync } = require('node:child_process');
const crypto = require('node:crypto');
const fs = require('node:fs');
const https = require('node:https');
const net = require('node:net');
const path = require('node:path');

function freePort() {
  return new Promise((resolve, reject) => {
    const srv = net.createServer();
    srv.on('error', reject);
    srv.listen(0, '127.0.0.1', () => {
      const { port } = srv.address();
      srv.close(() => resolve(port));
    });
  });
}

async function waitForHttp(url, timeoutMs = 60000) {
  const deadline = Date.now() + timeoutMs;
  while (Date.now() < deadline) {
    try {
      const res = await fetch(url);
      if (res.ok) return;
    } catch {
      // retry
    }
    await new Promise((r) => setTimeout(r, 300));
  }
  throw new Error(`Timed out waiting for ${url}`);
}

async function waitForPostgres(containerName, dbName, timeoutMs = 45000) {
  const deadline = Date.now() + timeoutMs;
  while (Date.now() < deadline) {
    try {
      execFileSync('docker', ['exec', containerName, 'psql', '-h', '127.0.0.1', '-U', 'postgres', '-d', dbName, '-c', 'SELECT 1;'], { stdio: 'ignore' });
      return;
    } catch {
      await new Promise((r) => setTimeout(r, 400));
    }
  }
  throw new Error(`Timed out waiting for PostgreSQL container ${containerName}`);
}

function sha256Hex(bufferOrStr) {
  return crypto.createHash('sha256').update(bufferOrStr).digest('hex');
}

function base64Url(buf) {
  return Buffer.from(buf).toString('base64').replace(/=/g, '').replace(/\+/g, '-').replace(/\//g, '_');
}

function signJwtRs256(privateKey, kid, payload) {
  const header = base64Url(JSON.stringify({ alg: 'RS256', typ: 'JWT', kid }));
  const body = base64Url(JSON.stringify(payload));
  const signer = crypto.createSign('RSA-SHA256');
  signer.update(`${header}.${body}`);
  const sig = base64Url(signer.sign(privateKey));
  return `${header}.${body}.${sig}`;
}

function writeJson(filePath, value) {
  fs.mkdirSync(path.dirname(filePath), { recursive: true });
  fs.writeFileSync(filePath, JSON.stringify(value, null, 2) + '\n', 'utf8');
}

async function stopChild(proc) {
  if (!proc || proc.exitCode !== null) return;
  proc.kill('SIGTERM');
  await Promise.race([
    new Promise((r) => proc.once('exit', r)),
    new Promise((r) => setTimeout(() => {
      if (proc.exitCode === null) proc.kill('SIGKILL');
      r();
    }, 5000)),
  ]);
}

async function startOidcAuthority(certsDir) {
  const certPath = path.join(certsDir, 'localhost.pem');
  const keyPath = path.join(certsDir, 'localhost.key');
  execFileSync('dotnet', [
    'dev-certs', 'https', '--export-path', certPath, '--format', 'Pem', '--no-password',
  ], { stdio: 'ignore' });

  const { publicKey, privateKey } = crypto.generateKeyPairSync('rsa', { modulusLength: 2048 });
  const jwk = publicKey.export({ format: 'jwk' });
  jwk.kid = 'p0-kid-1';
  jwk.use = 'sig';
  jwk.alg = 'RS256';
  const oidcPort = await freePort();
  const oidcIssuer = `https://localhost:${oidcPort}`;
  const server = https.createServer({ key: fs.readFileSync(keyPath), cert: fs.readFileSync(certPath) }, (req, res) => {
    res.setHeader('Content-Type', 'application/json');
    if (req.url === '/.well-known/openid-configuration') {
      res.end(JSON.stringify({ issuer: oidcIssuer, jwks_uri: `${oidcIssuer}/jwks` }));
      return;
    }
    if (req.url === '/jwks') {
      res.end(JSON.stringify({ keys: [jwk] }));
      return;
    }
    res.statusCode = 404;
    res.end('{}');
  });
  await new Promise((r) => server.listen(oidcPort, '127.0.0.1', r));
  return { server, oidcIssuer, privateKey };
}

function buildCustomerManifest() {
  return {
    schemaVersion: '1.0',
    project: 'customermgmt',
    description: 'Customer Management P0 Acceptance Application',
    types: [],
    entities: [
      {
        name: 'Customer',
        fields: [
          { id: 'customer-id', name: 'Id', type: 'uuid', required: true },
          { id: 'customer-name', name: 'Name', type: 'string', required: true },
          { id: 'customer-email', name: 'Email', type: 'string', required: true, unique: true },
          { id: 'customer-created-at', name: 'CreatedAt', type: 'string', required: true },
        ],
      },
      {
        name: 'CustomerCredit',
        fields: [
          { id: 'credit-id', name: 'Id', type: 'uuid', required: true },
          { id: 'credit-limit', name: 'CreditLimit', type: 'decimal', required: true, precision: 18, scale: 2 },
        ],
      },
    ],
    features: [
      {
        id: 'CUST.CUSTOMERS.LIST',
        name: 'ListCustomers',
        entityId: 'Customer',
        kind: 'query',
        implementation: 'generated',
        input: [],
        output: { id: 'customer-list', name: 'Customers', typeRef: 'Customer', required: true, collection: true },
        api: { method: 'GET', path: '/api/customers', operationId: 'cust_customers_list' },
        steps: ['authorize', 'query'],
      },
      {
        id: 'CUST.CUSTOMERS.CREATE',
        name: 'CreateCustomer',
        entityId: 'Customer',
        kind: 'crud',
        implementation: 'generated',
        sideEffect: 'write',
        input: [
          { id: 'cust-name', name: 'name', typeRef: 'string', required: true },
          { id: 'cust-email', name: 'email', typeRef: 'string', required: true },
          { id: 'cust-created-at', name: 'createdAt', typeRef: 'string', required: true },
        ],
        output: { id: 'new-customer', name: 'Customer', typeRef: 'Customer', required: true },
        api: { method: 'POST', path: '/api/customers', operationId: 'cust_customers_create' },
        steps: ['authorize', 'validate', 'create'],
      },
      {
        id: 'CUST.CREDIT.SET',
        name: 'SetCredit',
        entityId: 'CustomerCredit',
        kind: 'action',
        implementation: 'custom',
        input: [
          { id: 'credit-id', name: 'creditId', typeRef: 'uuid', required: true },
          { id: 'credit-limit', name: 'creditLimit', typeRef: 'decimal', required: true },
        ],
        output: { id: 'credit-result', name: 'CustomerCredit', typeRef: 'CustomerCredit', required: true },
        steps: ['authorize', 'validate', 'save'],
      },
    ],
    roles: [
      { id: 'Viewer', parents: [] },
      { id: 'Editor', parents: ['Viewer'] },
      { id: 'Admin', parents: ['Editor'] },
    ],
    grants: [
      { roleId: 'Viewer', featureId: 'CUST.CUSTOMERS.LIST', action: 'List', scopeKind: 'workspace' },
      { roleId: 'Editor', featureId: 'CUST.CUSTOMERS.CREATE', action: 'Create', scopeKind: 'workspace' },
    ],
    rules: [
      {
        id: 'CUSTOMER_CREDIT_MIN',
        entityId: 'CustomerCredit',
        featureId: 'CUST.CREDIT.SET',
        fieldId: 'credit-limit',
        kind: 'minimum',
        operand: 0,
        errorCode: 'CREDIT_MIN',
        message: 'Credit limit must be zero or greater',
        examples: [
          { given: -1, expectedValid: false },
          { given: 0, expectedValid: true },
        ],
      },
    ],
  };
}

module.exports = {
  freePort,
  waitForHttp,
  waitForPostgres,
  sha256Hex,
  signJwtRs256,
  writeJson,
  stopChild,
  startOidcAuthority,
  buildCustomerManifest,
};
