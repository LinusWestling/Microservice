const statusEl = document.getElementById("status");
const messagesEl = document.getElementById("messages");

function setStatus(message) {
  statusEl.textContent = message;
}

function getToken() {
  return localStorage.getItem("schoolchatToken");
}

async function api(path, options = {}) {
  const headers = { "Content-Type": "application/json", ...(options.headers || {}) };
  const token = getToken();
  if (token) {
    headers.Authorization = `Bearer ${token}`;
  }

  const response = await fetch(path, { ...options, headers });
  const text = await response.text();
  const data = text ? JSON.parse(text) : null;

  if (!response.ok) {
    throw new Error(data?.detail || response.statusText);
  }

  return data;
}

document.getElementById("register-form").addEventListener("submit", async (event) => {
  event.preventDefault();
  const form = new FormData(event.target);
  const payload = {
    username: form.get("username"),
    displayName: form.get("displayName"),
    password: form.get("password")
  };

  try {
    const result = await api("/api/users", {
      method: "POST",
      body: JSON.stringify(payload)
    });
    setStatus(`Created user ${result.username}`);
    event.target.reset();
  } catch (error) {
    setStatus(`Create user failed: ${error.message}`);
  }
});

document.getElementById("login-form").addEventListener("submit", async (event) => {
  event.preventDefault();
  const form = new FormData(event.target);
  const payload = {
    username: form.get("username"),
    password: form.get("password")
  };

  try {
    const result = await api("/api/auth/login", {
      method: "POST",
      body: JSON.stringify(payload)
    });
    localStorage.setItem("schoolchatToken", result.accessToken);
    setStatus(`Logged in as ${result.user.displayName}`);
    event.target.reset();
    await refreshMessages();
  } catch (error) {
    setStatus(`Login failed: ${error.message}`);
  }
});

document.getElementById("message-form").addEventListener("submit", async (event) => {
  event.preventDefault();
  const form = new FormData(event.target);
  const payload = {
    room: form.get("room"),
    content: form.get("content")
  };

  try {
    const result = await api("/api/messages", {
      method: "POST",
      body: JSON.stringify(payload)
    });
    setStatus(`Sent message ${result.id}`);
    event.target.querySelector('input[name="content"]').value = "";
    await refreshMessages();
  } catch (error) {
    setStatus(`Send failed: ${error.message}`);
  }
});

async function refreshMessages() {
  try {
    const room = document.querySelector('#message-form input[name="room"]').value || "general";
    const messages = await api(`/api/messages?room=${encodeURIComponent(room)}&limit=50&offset=0`);
    messagesEl.textContent = JSON.stringify(messages, null, 2);
    setStatus(`Loaded ${messages.length} messages`);
  } catch (error) {
    setStatus(`Refresh failed: ${error.message}`);
  }
}

document.getElementById("refresh-button").addEventListener("click", refreshMessages);
