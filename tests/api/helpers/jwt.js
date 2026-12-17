import crypto from 'node:crypto';

const DEFAULT_DEV_SECRET =
  process.env.HELPDESK_JWT_SECRET || 'LOCAL_DEV_ONLY_REPLACE_IN_PRODUCTION_32_CHARS_MIN';
const DEFAULT_ISSUER = process.env.HELPDESK_JWT_ISSUER || 'HelpDesk.Api';
const DEFAULT_AUDIENCE = process.env.HELPDESK_JWT_AUDIENCE || 'HelpDesk.Client';

export function base64UrlEncode(input) {
  const buf = typeof input === 'string' ? Buffer.from(input, 'utf8') : Buffer.from(input);
  return buf.toString('base64url');
}

export function decodeJwtParts(token) {
  const [headerB64, payloadB64, signatureB64] = token.split('.');
  return {
    headerB64,
    payloadB64,
    signatureB64,
    header: JSON.parse(Buffer.from(headerB64, 'base64url').toString('utf8')),
    payload: JSON.parse(Buffer.from(payloadB64, 'base64url').toString('utf8'))
  };
}

export function signHs256Jwt(
  payloadOverrides = {},
  {
    secret = DEFAULT_DEV_SECRET,
    issuer = DEFAULT_ISSUER,
    audience = DEFAULT_AUDIENCE,
    expiresInSeconds = 300,
    notBeforeOffsetSeconds = -10
  } = {}
) {
  const nowSec = Math.floor(Date.now() / 1000);
  const header = { alg: 'HS256', typ: 'JWT' };
  const payload = {
    sub: '1',
    'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier': '1',
    'http://schemas.microsoft.com/ws/2008/06/identity/claims/role': 'Admin',
    iss: issuer,
    aud: audience,
    nbf: nowSec + notBeforeOffsetSeconds,
    exp: nowSec + expiresInSeconds,
    ...payloadOverrides
  };

  const signingInput = `${base64UrlEncode(JSON.stringify(header))}.${base64UrlEncode(JSON.stringify(payload))}`;
  const sig = crypto.createHmac('sha256', secret).update(signingInput).digest('base64url');
  return `${signingInput}.${sig}`;
}

export function tamperJwtPayload(token, claimMutator) {
  const { headerB64, payload, signatureB64 } = decodeJwtParts(token);
  const mutated = claimMutator({ ...payload });
  return `${headerB64}.${base64UrlEncode(JSON.stringify(mutated))}.${signatureB64}`;
}

export function tamperJwtSignature(token) {
  const [headerB64, payloadB64, signatureB64] = token.split('.');
  const first = signatureB64[0] === 'A' ? 'B' : 'A';
  const badSig = `${first}${signatureB64.slice(1)}`;
  return `${headerB64}.${payloadB64}.${badSig}`;
}

export function createAlgNoneJwt(token) {
  const { payloadB64 } = decodeJwtParts(token);
  const noneHeader = base64UrlEncode(JSON.stringify({ alg: 'none', typ: 'JWT' }));
  return `${noneHeader}.${payloadB64}.`;
}
