.PHONY: build run test clean

build:
	dotnet build

run:
	bash ./run.sh

test:
	bash ./test.sh

clean:
	rm -rf bin obj
