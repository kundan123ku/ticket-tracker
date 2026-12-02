from fastapi import APIRouter, HTTPException

from app.auth import create_access_token, verify_login
from app.schemas import LoginRequest, TokenOut

router = APIRouter(prefix="/auth", tags=["auth"])


@router.post("/login", response_model=TokenOut)
async def login(data: LoginRequest) -> TokenOut:
    if not verify_login(data.username, data.password):
        # One message for both wrong username and wrong password.
        raise HTTPException(
            status_code=401,
            detail="Incorrect username or password",
            headers={"WWW-Authenticate": "Bearer"},
        )
    return TokenOut(access_token=create_access_token(data.username))
