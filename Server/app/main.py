"""HTTP API of the simulation server (FastAPI).

Endpoints:
- GET  /health                  -> check that the server is alive
- GET  /map                     -> the board at the start (to build the scene in Unity)
- POST /sessions                -> creates a new game; returns its id, board and state
- POST /sessions/{id}/step      -> plays the turn of one liquidator and returns the state

To run it, from Server/:  python -m uvicorn app.main:app --reload
"""

from uuid import uuid4

from fastapi import FastAPI, HTTPException
from pydantic import BaseModel

from app.board import Board
from app.model import RescueModel

app = FastAPI(title="Liquidadores: Rescate Radiactivo — simulation")

# Active sessions in memory: {id: model}. They are lost on restart.
sessions: dict[str, RescueModel] = {}


class CreateSessionRequest(BaseModel):
    seed: int | None = None


@app.get("/health")
def health():
    return {"status": "ok"}


@app.get("/map")
def get_map():
    """The board at the start: Unity uses it to build the scene"""
    return Board().as_dict()


@app.post("/sessions", status_code=201)
def create_session(request: CreateSessionRequest | None = None):
    seed = request.seed if request else None
    session_id = uuid4().hex
    model = RescueModel(rng=seed)
    sessions[session_id] = model
    return {"sessionId": session_id, "board": model.board.as_dict(), **model.state()}


@app.post("/sessions/{session_id}/step")
def step_session(session_id: str):
    model = sessions.get(session_id)
    if model is None:
        raise HTTPException(status_code=404, detail="Session not found")
    model.step()
    return {"sessionId": session_id, **model.state()}
