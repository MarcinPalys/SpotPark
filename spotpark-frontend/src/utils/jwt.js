// Reads the payload of the JWT issued by the backend (TokenService).
// .NET may write claim names either short ("nameid", "role") or as full URIs, so both are checked.
const ID_CLAIMS = ['nameid', 'sub', 'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier'];
const ROLE_CLAIMS = ['role', 'roles', 'http://schemas.microsoft.com/ws/2008/06/identity/claims/role'];
const EMAIL_CLAIMS = ['email', 'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress'];
const FIRST_NAME_CLAIMS = ['given_name', 'http://schemas.xmlsoap.org/ws/2005/05/identity/claims/givenname'];

function base64UrlDecode(part) {
  const base64 = part.replace(/-/g, '+').replace(/_/g, '/').padEnd(Math.ceil(part.length / 4) * 4, '=');
  const binary = atob(base64);
  const bytes = Uint8Array.from(binary, (c) => c.charCodeAt(0));
  return new TextDecoder().decode(bytes);
}

/** { id, roles[], email, firstName, exp } or null when the token cannot be read. */
export function decodeToken(token) {
  try {
    const payload = JSON.parse(base64UrlDecode(token.split('.')[1]));
    const pick = (keys) => keys.map((k) => payload[k]).find((v) => v != null);
    return {
      id: pick(ID_CLAIMS) ?? null,
      roles: [pick(ROLE_CLAIMS)].flat().filter(Boolean),
      email: pick(EMAIL_CLAIMS) ?? null,
      firstName: pick(FIRST_NAME_CLAIMS) ?? null,
      exp: payload.exp ?? null,
    };
  } catch {
    return null;
  }
}

export function isTokenExpired(decoded) {
  return Boolean(decoded?.exp) && decoded.exp * 1000 <= Date.now();
}
