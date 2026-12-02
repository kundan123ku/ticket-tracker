import secrets
from datetime import UTC, datetime, timedelta
from typing import Annotated

import jwt
from argon2 import PasswordHasher
from argon2.exceptions import InvalidHashError, VerificationError
from fastapi import Depends, HTTPException
from fastapi.security import HTTPAuthorizationCredentials, HTTPBearer

from app.config import AuthSettings

auth_settings = AuthSettings()  # type: ignore[call-arg]  # fails at startup if not configured

ALGORITHM = "HS256"
_hasher = PasswordHasher()
# auto_error=False: we raise the 401 ourselves so it matches our error format.
_bearer = HTTPBearer(auto_error=False)


def verify_login(username: str, password: str) -> bool:
    """Check the credentials against the demo user from the environment."""
    # The password is always checked, even for a wrong username, and the username
    # is compared in constant time, so response time does not reveal which was wrong.
    try:
        password_ok = _hasher.verify(auth_settings.auth_password_hash, password)
    except (VerificationError, InvalidHashError):
        password_ok = False
    username_ok = secrets.compare_digest(username, auth_settings.auth_username)
    return password_ok and username_ok


def create_access_token(username: str) -> str:
    expires = datetime.now(UTC) + timedelta(minutes=auth_settings.jwt_expire_minutes)
    return jwt.encode(
        {"sub": username, "exp": expires}, auth_settings.jwt_secret, algorithm=ALGORITHM
    )


def get_current_user(
    credentials: Annotated[HTTPAuthorizationCredentials | None, Depends(_bearer)],
) -> str:
    """Dependency for protected routes. Returns the username or raises 401."""
    unauthorized = {"WWW-Authenticate": "Bearer"}
    if credentials is None:
        raise HTTPException(status_code=401, detail="Not authenticated", headers=unauthorized)
    try:
        # Checks the signature and the "exp" (expiry) claim.
        claims = jwt.decode(credentials.credentials, auth_settings.jwt_secret, algorithms=[ALGORITHM])
    except jwt.InvalidTokenError:
        raise HTTPException(status_code=401, detail="Invalid or expired token", headers=unauthorized)
    if claims.get("sub") != auth_settings.auth_username:
        raise HTTPException(status_code=401, detail="Invalid or expired token", headers=unauthorized)
    return auth_settings.auth_username


CurrentUser = Annotated[str, Depends(get_current_user)]
