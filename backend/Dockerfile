FROM python:3.12-slim

# No .pyc files, and logs appear immediately in `docker logs`.
ENV PYTHONDONTWRITEBYTECODE=1 \
    PYTHONUNBUFFERED=1

WORKDIR /app

# Dependencies first: this layer is cached until requirements.txt changes.
COPY requirements.txt .
RUN pip install --no-cache-dir -r requirements.txt

COPY . .

# Do not run as root inside the container.
RUN adduser --disabled-password --no-create-home app
USER app

EXPOSE 8000

# Bring the database schema up to date, then start the API.
# DATABASE_URL must be provided as an environment variable.
CMD ["sh", "-c", "alembic upgrade head && uvicorn app.main:app --host 0.0.0.0 --port 8000"]
