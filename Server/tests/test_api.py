# HTTP endpoints.

from fastapi.testclient import TestClient

from app.main import app
from tests.fixed_game import FIXED_SEED

client = TestClient(app)


def test_health():
    response = client.get("/health")
    assert response.status_code == 200
    assert response.json() == {"status": "ok"}


def test_create_session_sends_the_board():
    response = client.post("/sessions", json={"seed": FIXED_SEED})
    assert response.status_code == 201
    data = response.json()
    assert data["board"] == client.get("/map").json()
    assert data["tick"] == 0
    assert data["houseDamage"] == 0
    assert data["borders"] == []


def test_create_session_without_body():
    assert client.post("/sessions").status_code == 201


def test_each_step_advances_one_tick():
    session_id = client.post("/sessions").json()["sessionId"]
    for tick in range(1, 4):
        response = client.post(f"/sessions/{session_id}/step")
        assert response.status_code == 200
        assert response.json()["sessionId"] == session_id
        assert response.json()["tick"] == tick


def test_sessions_are_independent():
    a = client.post("/sessions").json()["sessionId"]
    b = client.post("/sessions").json()["sessionId"]
    client.post(f"/sessions/{a}/step")
    assert client.post(f"/sessions/{a}/step").json()["tick"] == 2
    assert client.post(f"/sessions/{b}/step").json()["tick"] == 1


def test_unknown_session():
    assert client.post("/sessions/nope/step").status_code == 404
