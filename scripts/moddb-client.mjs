import fs from "node:fs";
import * as cheerio from "cheerio";

export const DEFAULT_BASE_URL = "https://mods.vintagestory.at";
const USER_AGENT = "vintage-story-mods-publisher (+https://github.com/FrovaHappy/vintage-story-mods)";

export class PublishError extends Error {
  constructor(message, status) {
    super(message);
    this.name = "PublishError";
    this.status = status;
  }
}

/** Accepts either a full Cookie header or a bare vs_websessionkey value. */
export function normalizeCookie(raw) {
  const value = String(raw ?? "").trim();
  if (!value) return "";
  if (value.includes("vs_websessionkey=")) return value;
  return `vs_websessionkey=${value}`;
}

export function scrapeUser(html) {
  const block = /window\.user\s*=\s*\{([^}]*)\}/.exec(html);
  if (!block) return null;
  const hash = /hash\s*:\s*(?:"([^"]+)"|'([^']+)'|null)/.exec(block[1]);
  const at = /at\s*:\s*(?:"([^"]+)"|'([^']+)'|null)/.exec(block[1]);
  if (!hash && !at) return null;
  return {
    hash: hash?.[1] ?? hash?.[2] ?? null,
    at: at?.[1] ?? at?.[2] ?? null,
  };
}

export function isLoginPage(html) {
  return /<title>Vintage Story Game Account<\/title>/i.test(html);
}

export function extractMessages(html) {
  const $ = cheerio.load(html);
  const messages = [];
  $("#message-container > div").each((_, el) => {
    const text = $(el).text().replace(/\s+/g, " ").trim();
    if (text) messages.push(text);
  });
  if (!messages.length) {
    $(".bg-error").each((_, el) => {
      const text = $(el).text().replace(/\s+/g, " ").trim();
      if (text) messages.push(text);
    });
  }
  return messages;
}

/** Serializes the server-rendered ModDB form exactly like a browser would submit it. */
export function serializeForm(html, formSelector) {
  const $ = cheerio.load(html);
  const form = $(formSelector).first();
  const fields = {};
  const add = (name, value) => {
    const existing = fields[name];
    if (existing === undefined) fields[name] = value;
    else if (Array.isArray(existing)) existing.push(value);
    else fields[name] = [existing, value];
  };

  form.find("input").each((_, el) => {
    const $el = $(el);
    if ($el.attr("disabled") !== undefined) return;
    const name = $el.attr("name");
    if (!name) return;
    const type = ($el.attr("type") ?? "text").toLowerCase();
    if (["submit", "button", "reset", "file", "image"].includes(type)) return;
    if (type === "checkbox" || type === "radio") {
      if ($el.attr("checked") !== undefined) add(name, $el.attr("value") ?? "on");
      return;
    }
    add(name, $el.attr("value") ?? "");
  });

  form.find("textarea").each((_, el) => {
    const $el = $(el);
    if ($el.attr("disabled") !== undefined) return;
    const name = $el.attr("name");
    if (!name) return;
    add(name, $el.text() ?? "");
  });

  form.find("select").each((_, el) => {
    const $el = $(el);
    if ($el.attr("disabled") !== undefined) return;
    const name = $el.attr("name");
    if (!name) return;
    const selected = $el
      .find("option")
      .filter((_, option) => $(option).attr("selected") !== undefined)
      .map((_, option) => $(option).attr("value") ?? "")
      .get();
    if ($el.attr("multiple") !== undefined) {
      for (const value of selected) add(name, value);
    } else {
      add(name, selected[0] ?? $el.find("option").first().attr("value") ?? "");
    }
  });

  return fields;
}

function encodeForm(fields) {
  const params = new URLSearchParams();
  for (const [key, value] of Object.entries(fields)) {
    if (value === undefined) continue;
    if (Array.isArray(value)) {
      for (const item of value) params.append(key, String(item));
    } else {
      params.append(key, String(value));
    }
  }
  return params.toString();
}

export class ModdbClient {
  constructor({ baseUrl = DEFAULT_BASE_URL, cookie = "", fetchImpl = fetch } = {}) {
    this.baseUrl = baseUrl.replace(/\/+$/, "");
    this.origin = new URL(this.baseUrl).origin;
    this.cookie = normalizeCookie(cookie);
    this.fetchImpl = fetchImpl;
    this.at = null;
    this.hash = null;
  }

  headers(extra = {}) {
    const headers = { "user-agent": USER_AGENT };
    if (this.cookie) headers.cookie = this.cookie;
    return { ...headers, ...extra };
  }

  async request(pathOrUrl, { method = "GET", body, headers } = {}) {
    const followRedirects = method === "GET";
    let url = new URL(pathOrUrl, `${this.baseUrl}/`);
    for (let redirects = 0; redirects < 8; redirects++) {
      const response = await this.fetchImpl(url.toString(), {
        method,
        headers: this.headers(headers),
        body,
        redirect: "manual",
      });
      if (!followRedirects) return this.decode(response, url.toString());
      if ([301, 302, 303, 307, 308].includes(response.status)) {
        const location = response.headers.get("location");
        if (!location) return this.decode(response, url.toString());
        const next = new URL(location, url);
        if (next.origin !== this.origin) {
          const cross = await this.fetchImpl(next.toString(), {
            headers: { "user-agent": USER_AGENT },
            redirect: "follow",
          });
          return this.decode(cross, cross.url);
        }
        url = next;
        continue;
      }
      return this.decode(response, url.toString());
    }
    throw new PublishError(`Too many redirects while fetching ${pathOrUrl}`);
  }

  async decode(response, url) {
    return {
      status: response.status,
      url,
      headers: response.headers,
      text: await response.text(),
    };
  }

  assertLoggedIn(response) {
    if (new URL(response.url).origin !== this.origin || isLoginPage(response.text)) {
      throw new PublishError(
        "The ModDB session has expired. Refresh the VSMODDB_COOKIE secret with a new vs_websessionkey value.",
        401,
      );
    }
    const user = scrapeUser(response.text);
    if (!user?.at || !user?.hash) {
      throw new PublishError(
        "The ModDB session is not valid. Refresh the VSMODDB_COOKIE secret with a new vs_websessionkey value.",
        401,
      );
    }
  }

  async ensureSession() {
    if (!this.cookie) {
      throw new PublishError("Missing VSMODDB_COOKIE. Set it to the vs_websessionkey cookie value.");
    }
    if (this.at && this.hash) return;
    const response = await this.request("/home");
    this.assertLoggedIn(response);
    const user = scrapeUser(response.text);
    this.at = user.at;
    this.hash = user.hash;
  }

  async getLoggedIn(pathOrUrl) {
    await this.ensureSession();
    const response = await this.request(pathOrUrl);
    this.assertLoggedIn(response);
    const user = scrapeUser(response.text);
    if (user?.at) {
      this.at = user.at;
      this.hash = user.hash ?? this.hash;
    }
    return response;
  }

  async getPublicJson(pathOrUrl) {
    const response = await this.request(pathOrUrl);
    let json;
    try {
      json = JSON.parse(response.text);
    } catch {
      throw new PublishError(
        `ModDB returned non-JSON (HTTP ${response.status}) for ${pathOrUrl}: ${response.text.slice(0, 200)}`,
        response.status,
      );
    }
    const code = Number(json?.statuscode ?? response.status);
    if (response.status >= 400 || code >= 400) {
      throw new PublishError(
        String(json?.errormessage ?? json?.error ?? `ModDB API error (HTTP ${code})`),
        code,
      );
    }
    return json;
  }

  async postForm(pathOrUrl, fields) {
    await this.ensureSession();
    return this.request(pathOrUrl, {
      method: "POST",
      headers: { "content-type": "application/x-www-form-urlencoded" },
      body: encodeForm({ ...fields, at: this.at }),
    });
  }

  async postMultipart(pathOrUrl, fields, file) {
    await this.ensureSession();
    const form = new FormData();
    for (const [key, value] of Object.entries({ ...fields, at: this.at })) {
      if (value === undefined) continue;
      if (Array.isArray(value)) {
        for (const item of value) form.append(key, String(item));
      } else {
        form.append(key, String(value));
      }
    }
    const data = await fs.promises.readFile(file.path);
    form.append(
      "newfile",
      new Blob([data], { type: "application/zip" }),
      file.filename,
    );
    return this.request(pathOrUrl, { method: "POST", body: form });
  }

  assertSaved(response, action) {
    if (isLoginPage(response.text)) {
      throw new PublishError(
        `${action} failed because the ModDB session expired. Refresh the VSMODDB_COOKIE secret.`,
        401,
      );
    }
    if (response.status === 303) {
      return response.headers.get("location");
    }
    if (response.status === 200) {
      const messages = extractMessages(response.text);
      throw new PublishError(
        `${action} failed:\n${messages.length ? messages.map((m) => `- ${m}`).join("\n") : "ModDB re-rendered the form without a specific error."}`,
      );
    }
    throw new PublishError(`${action} failed (HTTP ${response.status}).`, response.status);
  }
}
