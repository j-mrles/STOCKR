.PHONY: help backend-restore run-backend run-backend-local frontend-install run-frontend run-python kill-ports run-all run-network

BACKEND_PROJECT=backend/src/Stockr.Api/Stockr.Api.csproj
FRONTEND_DIR=frontend
PYTHON_DIR=auth_service
THENEWSAPI_KEY?=AEGLcQ519KsgbCefKfSvU9efvxAF2OA11CoJ4MTS

help:
	@echo "Makefile targets:"
	@echo "  make backend-restore     - restore .NET backend dependencies"
	@echo "  make run-backend         - run the .NET backend (network accessible)"
	@echo "  make run-backend-local   - run backend on localhost only"
	@echo "  make frontend-install    - install frontend dependencies"
	@echo "  make run-frontend        - run the Angular frontend (http://localhost:4200)"
	@echo "  make kill-ports          - kill processes on ports 5100 and 4200"
	@echo "  make run-python          - run the Python signal service on port 8000"
	@echo "  make run-all             - kill ports and run all services"
	@echo "  make run-network         - start all services for network access (phone)"
	@echo "  make get-ip              - display your local IP address"

backend-restore:
	dotnet restore $(BACKEND_PROJECT)

run-backend:
	@-lsof -ti:5100 | xargs kill -9 2>/dev/null || true
	dotnet run --project $(BACKEND_PROJECT) --urls http://0.0.0.0:5100

run-backend-local:
	@-lsof -ti:5100 | xargs kill -9 2>/dev/null || true
	dotnet run --project $(BACKEND_PROJECT) --urls http://localhost:5100

frontend-install:
	cd $(FRONTEND_DIR) && npm install

run-frontend: frontend-install
	@-lsof -ti:4200 | xargs kill -9 2>/dev/null || true
	cd $(FRONTEND_DIR) && npm start

run-python:
	@-lsof -ti:8000 | xargs kill -9 2>/dev/null || true
	cd $(PYTHON_DIR) && THENEWSAPI_KEY=$(THENEWSAPI_KEY) venv/bin/uvicorn main:app --port 8000

kill-ports:
	@echo "Killing processes on ports 5100, 8000, and 4200..."
	@-lsof -ti:5100 | xargs kill -9 2>/dev/null || true
	@-lsof -ti:8000 | xargs kill -9 2>/dev/null || true
	@-lsof -ti:4200 | xargs kill -9 2>/dev/null || true
	@echo "Ports cleared!"

run-all: kill-ports
	@echo "Starting all services..."
	@echo ""
	@echo "Starting .NET backend on port 5100..."
	@dotnet run --project $(BACKEND_PROJECT) --urls http://localhost:5100 &
	@sleep 3
	@echo "Starting Python signal service on port 8000..."
	@cd $(PYTHON_DIR) && THENEWSAPI_KEY=$(THENEWSAPI_KEY) venv/bin/uvicorn main:app --port 8000 &
	@sleep 2
	@echo "Starting Angular frontend on port 4200..."
	@cd $(FRONTEND_DIR) && npm start &
	@echo ""
	@echo "All services starting!"
	@echo "  Backend:  http://localhost:5100"
	@echo "  Python:   http://localhost:8000"
	@echo "  Frontend: http://localhost:4200"

run-network: kill-ports
	@echo "Starting all services for NETWORK ACCESS (phone)..."
	@echo ""
	@$(eval LOCAL_IP := $(shell ipconfig getifaddr en0 2>/dev/null || hostname -I | awk '{print $$1}' || echo "YOUR_LOCAL_IP"))
	@echo "Your local IP: $(LOCAL_IP)"
	@echo ""
	@echo "Starting .NET backend on port 5100 (network accessible)..."
	@dotnet run --project $(BACKEND_PROJECT) --urls http://0.0.0.0:5100 &
	@sleep 3
	@echo "Starting Angular frontend on port 4200 (network accessible)..."
	@cd $(FRONTEND_DIR) && npm start -- --configuration=network &
	@echo ""
	@echo "All services starting for network access!"
	@echo ""
	@echo "Access from your phone:"
	@echo "   Frontend: http://$(LOCAL_IP):4200"
	@echo "   Backend:  http://$(LOCAL_IP):5100"
	@echo ""
	@echo "Make sure your phone is on the same WiFi network!"

get-ip:
	@echo "Your local IP address(es):"
	@ipconfig getifaddr en0 2>/dev/null || hostname -I 2>/dev/null || echo "Could not detect IP. Try: ipconfig (Windows) or ifconfig (Linux/Mac)"
